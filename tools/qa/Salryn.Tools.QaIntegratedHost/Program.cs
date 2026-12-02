using System.Text.Json;
using Microsoft.Data.Sqlite;
using Salryn.Api.Local;
using Salryn.Composition.Local;
using Salryn.Core.Models;
using Salryn.Core.Models.ProcureToPay;
using Salryn.Core.Security;
using Salryn.Core.Services;
using Salryn.Infrastructure.Data.Bootstrap;
using Salryn.Infrastructure.Data.Seeding;
using Salryn.Infrastructure.Data.Services;
using Salryn.Infrastructure.Paths;
using Salryn.Infrastructure.Security;

if (args.Any(a => string.Equals(a, "--self-test", StringComparison.OrdinalIgnoreCase)))
{
    return QaHostSafetyGuards.RunNegativeSelfTests();
}

string host = GetArg(args, "--host") ?? "127.0.0.1";
string portRaw = GetArg(args, "--port") ?? throw new InvalidOperationException("FAIL-CLOSED: --port is required.");
string tempRoot = GetArg(args, "--data-root") ?? throw new InvalidOperationException("FAIL-CLOSED: --data-root is required.");
string token = Environment.GetEnvironmentVariable("SALRYN_DISPOSABLE_TEST_TOKEN")
    ?? throw new InvalidOperationException("FAIL-CLOSED: SALRYN_DISPOSABLE_TEST_TOKEN is required.");
string markerPath = Environment.GetEnvironmentVariable("SALRYN_DISPOSABLE_MARKER_PATH")
    ?? throw new InvalidOperationException("FAIL-CLOSED: SALRYN_DISPOSABLE_MARKER_PATH is required.");

string reqUser = Environment.GetEnvironmentVariable("SALRYN_QA_REQUESTER_USER") ?? "lpi-requester";
string reqPass = RequireSecret("SALRYN_QA_REQUESTER_PASS");
string mgrUser = Environment.GetEnvironmentVariable("SALRYN_QA_MANAGER_USER") ?? "lpi-manager";
string mgrPass = RequireSecret("SALRYN_QA_MANAGER_PASS");
string admUser = Environment.GetEnvironmentVariable("SALRYN_QA_ADMIN_USER") ?? "lpi-admin";
string admPass = RequireSecret("SALRYN_QA_ADMIN_PASS");
string legUser = Environment.GetEnvironmentVariable("SALRYN_QA_LEGACY_USER") ?? "lpi-legacy-finance";
string legPass = RequireSecret("SALRYN_QA_LEGACY_PASS");

QaHostSafetyGuards.ValidateHostAndPort(host, portRaw, out int port);
QaHostSafetyGuards.ValidateDisposableDataRoot(tempRoot);
QaHostSafetyGuards.ValidateNonce(token);

string hostUrl = $"http://{host}:{port}";
Directory.CreateDirectory(tempRoot);
DbPaths paths = DbPaths.CreateDevelopment(tempRoot);
QaHostSafetyGuards.ValidateDisposableDatabasePath(paths.DatabasePath);

SalrynLocalComposition composition = SalrynLocalComposition.Create(paths);
await composition.InitializeDatabaseAsync().ConfigureAwait(false);

// 1. Complete first-run store bootstrap through the real application service (Admin role)
var bootstrapRes = composition.DatabaseInitialization.CreateFirstAdmin(
    new AdminBootstrapRequest(
        StoreName: "Salryn QA Disposable Store",
        BusinessName: "Salryn QA General Merchandise",
        Address: "QA Loopback Sandbox",
        ContactNumber: "09170000000",
        Tin: "000-000-000-000",
        ReceiptWidthMm: 80,
        AdminUsername: admUser,
        AdminDisplayName: "QA Disposable Admin",
        AdminPassword: admPass));

if (bootstrapRes.IsFailure)
{
    throw new InvalidOperationException($"Bootstrap failed: {bootstrapRes.ErrorDetail.Code} - {bootstrapRes.ErrorDetail.Message}");
}

Guid adminId = bootstrapRes.Value.AdminUserId;

// 2. Seed exact least-privilege QA personas for integrated-host-lpi-acceptance.spec.ts
string nowUtc = DateTimeOffset.UtcNow.ToString("O");
using (var conn = new SqliteConnection($"Data Source={paths.DatabasePath}"))
{
    conn.Open();
    using var tx = conn.BeginTransaction();

    // Ensure legacy specialist role exists with ZERO permissions (Issue #64 / D01 contract)
    Exec(conn, tx,
        "INSERT OR IGNORE INTO roles (id, name, is_system_role, created_at) VALUES ($id, 'Finance Manager', 1, $now);",
        ("$id", DefaultSeedData.FinanceManagerRoleId), ("$now", nowUtc));

    SeedUser(conn, tx, reqUser, "QA LPI Requester", HashOrThrow(reqPass), DefaultSeedData.CashierRoleId, nowUtc);
    SeedUser(conn, tx, mgrUser, "QA LPI Manager", HashOrThrow(mgrPass), DefaultSeedData.ManagerRoleId, nowUtc);
    SeedUser(conn, tx, legUser, "QA Legacy Finance", HashOrThrow(legPass), DefaultSeedData.FinanceManagerRoleId, nowUtc);

    // Seed two active resale products using genuinely fractional measurement unit 'Kilogram'
    SeedProduct(conn, tx, "LPI-QA-001", "4809900000011", "Alpha Coffee Beans 1kg", "Kilogram", 25_000, 45_000, 10_000, 2_000, nowUtc);
    SeedProduct(conn, tx, "LPI-QA-002", "4809900000028", "Beta Raw Sugar 1kg", "Kilogram", 8_000, 15_000, 10_000, 2_000, nowUtc);

    tx.Commit();
}

// 3. Seed two LPI suppliers via the real SqliteProcureToPayService
SqliteProcureToPayService lpiService = new(composition.ConnectionFactory, TimeProvider.System);
var sup1 = await lpiService.CreateSupplierAsync(new CreateLpiSupplierRequest(
    "QA-SUP-01", "Apex Roasters & Dairy Supply Inc.", "Ana Cruz", "09171110001", "qa-sup1@disposable.local", "Manila", "111-222-333-000", 30, 3, null, adminId));
if (sup1.IsFailure) throw new InvalidOperationException($"Seed supplier 1 failed: {sup1.ErrorDetail.Code}");

var sup2 = await lpiService.CreateSupplierAsync(new CreateLpiSupplierRequest(
    "QA-SUP-02", "Zenith Metro Distributors", "Ben Reyes", "09171110002", "qa-sup2@disposable.local", "Cebu", "444-555-666-000", 15, 2, null, adminId));
if (sup2.IsFailure) throw new InvalidOperationException($"Seed supplier 2 failed: {sup2.ErrorDetail.Code}");

// 4. Write canonical disposable marker JSON (verified by integrated-host-lpi-acceptance.spec.ts)
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(markerPath))!);
var marker = new
{
    token,
    isDisposableTest = true,
    databasePath = paths.DatabasePath,
    hostUrl,
    processId = Environment.ProcessId
};
File.WriteAllText(markerPath, JsonSerializer.Serialize(marker, new JsonSerializerOptions { WriteIndented = true }));

// 5. Start real unmodified LocalApiApplicationFactory (real LocalLicenseService — zero licensing bypass)
var app = await LocalApiApplicationFactory.CreateAsync(
    Array.Empty<string>(),
    new LocalApiApplicationOptions
    {
        Url = hostUrl,
        Composition = composition,
        InitializeDatabase = false,
        EnableStaticWebAssets = true,
        WriteDevelopmentDatabasePath = false,
        TestHostNonce = token
    }).ConfigureAwait(false);

Console.WriteLine($"[QaIntegratedHost] READY url={hostUrl} pid={Environment.ProcessId} db={paths.DatabasePath}");
await app.RunAsync().ConfigureAwait(false);
return 0;

static string? GetArg(string[] args, string name)
{
    int idx = Array.FindIndex(args, a => string.Equals(a, name, StringComparison.OrdinalIgnoreCase));
    return idx >= 0 && idx + 1 < args.Length ? args[idx + 1] : null;
}

static string RequireSecret(string envName)
{
    string? val = Environment.GetEnvironmentVariable(envName);
    if (string.IsNullOrWhiteSpace(val) || val.Length < 8)
    {
        throw new InvalidOperationException($"FAIL-CLOSED: Required temporary QA credential '{envName}' is missing or shorter than 8 characters.");
    }
    return val;
}

static void Exec(SqliteConnection conn, SqliteTransaction tx, string sql, params (string Key, object Value)[] parameters)
{
    using var cmd = conn.CreateCommand();
    cmd.Transaction = tx;
    cmd.CommandText = sql;
    foreach (var (k, v) in parameters) cmd.Parameters.AddWithValue(k, v);
    cmd.ExecuteNonQuery();
}

static string HashOrThrow(string password)
{
    var res = SalrynPasswordHasher.HashPassword(password);
    if (res.IsFailure) throw new InvalidOperationException($"Password hash failed: {res.ErrorDetail.Code}");
    return res.Value;
}

static void SeedUser(SqliteConnection conn, SqliteTransaction tx, string username, string displayName, string hash, string roleId, string nowUtc)
{
    Exec(conn, tx,
        "INSERT INTO users (id, username, display_name, password_hash, role_id, status, created_at) VALUES ($id, $u, $d, $h, $r, 1, $now);",
        ("$id", Guid.NewGuid().ToString("D")), ("$u", username), ("$d", displayName), ("$h", hash), ("$r", roleId), ("$now", nowUtc));
}

static void SeedProduct(SqliteConnection conn, SqliteTransaction tx, string sku, string barcode, string name, string unitName, long costCents, long sellCents, long stockX1000, long reorderX1000, string nowUtc)
{
    string id = Guid.NewGuid().ToString("D");
    Exec(conn, tx, """
        INSERT INTO products (id, sku, barcode, name, unit_id, cost_price_cents, selling_price_cents, stock_on_hand_x1000, reorder_level_x1000, track_stock, allow_discount, is_active, created_at, updated_at)
        VALUES ($id, $sku, $bc, $name, (SELECT id FROM units WHERE is_active=1 AND lower(trim(name))=lower(trim($unit)) LIMIT 1), $cost, $sell, $stock, $reorder, 1, 1, 1, $now, $now);
        """,
        ("$id", id), ("$sku", sku), ("$bc", barcode), ("$name", name), ("$unit", unitName),
        ("$cost", costCents), ("$sell", sellCents), ("$stock", stockX1000), ("$reorder", reorderX1000), ("$now", nowUtc));

    Exec(conn, tx, """
        INSERT OR IGNORE INTO product_stock_buckets (id, product_id, location_id, bucket_status, quantity_x1000, updated_at)
        SELECT lower(hex(randomblob(16))), $id, loc.id, 'Available', $stock, $now
        FROM inventory_locations loc WHERE loc.code = 'MAIN-STORE';
        """,
        ("$id", id), ("$stock", stockX1000), ("$now", nowUtc));
}

public static class QaHostSafetyGuards
{
    public static void ValidateHostAndPort(string host, string portRaw, out int port)
    {
        string h = (host ?? string.Empty).Trim();
        if (!string.Equals(h, "127.0.0.1", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(h, "localhost", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"FAIL-CLOSED: Non-loopback host '{host}' is forbidden.");
        }

        if (!int.TryParse(portRaw, out port) || port < 1024 || port > 65535)
        {
            throw new InvalidOperationException($"FAIL-CLOSED: Port '{portRaw}' must be an ephemeral unprivileged port (1024-65535).");
        }

        if (port == 5299)
        {
            throw new InvalidOperationException("FAIL-CLOSED: Production default port 5299 is forbidden for disposable QA runs.");
        }
    }

    public static void ValidateDisposableDataRoot(string dataRoot)
    {
        if (string.IsNullOrWhiteSpace(dataRoot))
        {
            throw new InvalidOperationException("FAIL-CLOSED: Data root cannot be empty.");
        }

        string full = Path.GetFullPath(dataRoot);
        string tempBase = Path.GetFullPath(Path.GetTempPath());
        AssertNotProductionPath(full);

        if (!full.StartsWith(tempBase, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"FAIL-CLOSED: Disposable data root must reside under system temp '{tempBase}', got '{full}'.");
        }

        string leaf = Path.GetFileName(full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        if (!leaf.StartsWith("salryn-qa-disposable-", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"FAIL-CLOSED: Disposable data root folder must start with 'salryn-qa-disposable-', got '{leaf}'.");
        }
    }

    public static void ValidateDisposableDatabasePath(string dbPath)
    {
        string full = Path.GetFullPath(dbPath);
        AssertNotProductionPath(full);
        string tempBase = Path.GetFullPath(Path.GetTempPath());
        if (!full.StartsWith(tempBase, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"FAIL-CLOSED: Database path must reside under system temp '{tempBase}', got '{full}'.");
        }
    }

    public static void ValidateNonce(string nonce)
    {
        if (string.IsNullOrWhiteSpace(nonce) || nonce.Trim().Length < 16)
        {
            throw new InvalidOperationException("FAIL-CLOSED: Disposable test nonce must be at least 16 characters.");
        }
    }

    private static void AssertNotProductionPath(string fullPath)
    {
        string lower = fullPath.ToLowerInvariant();
        if (lower.Contains(@"programdata\salryn") ||
            lower.Contains(@"program files\") ||
            lower.Contains(@"program files (x86)\") ||
            lower.Contains(@"appdata\local\salryn"))
        {
            throw new InvalidOperationException($"FAIL-CLOSED: Production or installed application path is forbidden: '{fullPath}'.");
        }
    }

    public static int RunNegativeSelfTests()
    {
        ExpectReject("reject-port-5299", () => ValidateHostAndPort("127.0.0.1", "5299", out _));
        ExpectReject("reject-wildcard-host", () => ValidateHostAndPort("0.0.0.0", "5411", out _));
        ExpectReject("reject-lan-host", () => ValidateHostAndPort("192.168.1.50", "5411", out _));
        ExpectReject("reject-privileged-port", () => ValidateHostAndPort("127.0.0.1", "80", out _));
        ExpectReject("reject-programdata-path", () => ValidateDisposableDataRoot(@"C:\ProgramData\Salryn"));
        ExpectReject("reject-programfiles-path", () => ValidateDisposableDataRoot(@"C:\Program Files\Kirjane Information Technology Services\Salryn General Merchandise"));
        ExpectReject("reject-localappdata-salryn", () => ValidateDisposableDataRoot(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Salryn")));
        ExpectReject("reject-non-disposable-temp-name", () => ValidateDisposableDataRoot(Path.Combine(Path.GetTempPath(), "ordinary-folder")));
        ExpectReject("reject-short-nonce", () => ValidateNonce("short"));

        // Positive control
        ValidateHostAndPort("127.0.0.1", "5411", out int okPort);
        if (okPort != 5411) throw new InvalidOperationException("Positive port control failed.");
        ValidateDisposableDataRoot(Path.Combine(Path.GetTempPath(), "salryn-qa-disposable-selftest"));
        ValidateNonce("0123456789abcdef0123456789abcdef");

        Console.WriteLine("QA_HOST_SAFETY_SELF_TEST: 9/9 negative rejections + 3/3 positive controls PASS.");
        return 0;
    }

    private static void ExpectReject(string caseName, Action action)
    {
        try
        {
            action();
        }
        catch (InvalidOperationException)
        {
            Console.WriteLine($"  [PASS] {caseName}");
            return;
        }
        throw new InvalidOperationException($"Safety self-test '{caseName}' unexpectedly succeeded instead of failing closed.");
    }
}
