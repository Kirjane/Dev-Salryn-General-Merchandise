using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Salryn.Api.Local;
using Salryn.Api.Local.Auth;
using Salryn.Composition.Local;
using Salryn.Core.Models;
using Salryn.Core.Security;
using Salryn.Core.Services.Licensing;
using Salryn.Core.ReadModels;
using Salryn.Infrastructure.Data.Seeding;
using Salryn.Infrastructure.Paths;

int checks = 0;

if (!OperatingSystem.IsWindows() && PdfSharp.Fonts.GlobalFontSettings.FontResolver is null)
{
    PdfSharp.Fonts.GlobalFontSettings.FontResolver = new HostQaFontResolver();
}

void Check(bool condition, string name)
{
    if (!condition)
        throw new Exception("FAIL: " + name);

    checks++;
    Console.WriteLine("PASS: " + name);
}

static HttpClient CreateClient(Uri baseAddress, LocalApiSession? session = null)
{
    var client = new HttpClient { BaseAddress = baseAddress };
    if (session is not null)
    {
        client.DefaultRequestHeaders.Add(
            "Cookie",
            $"{LocalApiSessionService.SessionCookieName}={session.SessionId}");
    }
    return client;
}

static Uri ResolveBaseAddress(WebApplication app)
{
    var server = app.Services.GetRequiredService<IServer>();
    var addresses = server.Features.Get<IServerAddressesFeature>()?.Addresses;
    string address = addresses?.FirstOrDefault(a => !string.IsNullOrWhiteSpace(a))
        ?? throw new InvalidOperationException("Started host did not publish an HTTP address.");
    return new Uri(address.TrimEnd('/') + "/");
}

string root = Path.Combine(
    Path.GetTempPath(),
    $"salryn-integrated-host-qa-{Guid.NewGuid():N}");

bool testsSucceeded = false;
WebApplication? app = null;

try
{
    DbPaths dbPaths = DbPaths.CreateDevelopment(root);
    SalrynLocalComposition composition = SalrynLocalComposition.Create(dbPaths);
    await composition.InitializeDatabaseAsync();

    Guid adminId = Guid.NewGuid();
    Guid admin2Id = Guid.NewGuid();
    Guid limitedId = Guid.NewGuid();
    Guid shopId = Guid.Parse("00000000-0000-0000-0000-000000000501");
    Guid warehouseId = Guid.Parse("00000000-0000-0000-0000-000000000505");
    string now = DateTimeOffset.UtcNow.ToString("O");
    string today = DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd");

    string pieceUnitId;
    using (var conn = composition.ConnectionFactory.CreateConnection())
    {
        conn.Open();
        using (var unitCmd = conn.CreateCommand())
        {
            unitCmd.CommandText = "SELECT id FROM units WHERE name = 'Piece' LIMIT 1;";
            pieceUnitId = Convert.ToString(unitCmd.ExecuteScalar())!;
        }

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO users (id, username, display_name, password_hash, role_id, status, created_at)
            VALUES
                ($a1, 'host-admin-1', 'Host Admin 1', 'synthetic', (SELECT id FROM roles LIMIT 1), 1, $now),
                ($a2, 'host-admin-2', 'Host Admin 2', 'synthetic', (SELECT id FROM roles LIMIT 1), 1, $now),
                ($lim, 'host-limited', 'Host Limited', 'synthetic', (SELECT id FROM roles LIMIT 1), 1, $now);
            """;
        cmd.Parameters.AddWithValue("$a1", adminId.ToString("D"));
        cmd.Parameters.AddWithValue("$a2", admin2Id.ToString("D"));
        cmd.Parameters.AddWithValue("$lim", limitedId.ToString("D"));
        cmd.Parameters.AddWithValue("$now", now);
        cmd.ExecuteNonQuery();
    }

    string[] allPermissions = DefaultSeedData.RolePermissions
        .Select(rp => rp.Permission)
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .ToArray();

    var sessionStore = new InMemoryLocalApiSessionStore();
    var adminSession = sessionStore.Create(new AuthenticatedUserReadModel(
        adminId, "host-admin-1", "Host Admin 1", "Admin", UserStatus.Active, allPermissions));
    var admin2Session = sessionStore.Create(new AuthenticatedUserReadModel(
        admin2Id, "host-admin-2", "Host Admin 2", "Admin", UserStatus.Active, allPermissions));
    var limitedSession = sessionStore.Create(new AuthenticatedUserReadModel(
        limitedId, "host-limited", "Host Limited", "Cashier", UserStatus.Active,
        new[] { DefaultSeedData.Permissions.ProductsView }));

    app = await LocalApiApplicationFactory.CreateAsync(
        new[] { "--dev" },
        new LocalApiApplicationOptions
        {
            Url = "http://127.0.0.1:0",
            Composition = composition,
            InitializeDatabase = false,
            SessionStore = sessionStore,
            LicenseService = new HostQaLicenseService(),
            EnableStaticWebAssets = false,
            WriteDevelopmentDatabasePath = false
        });

    await app.StartAsync();
    Uri baseAddress = ResolveBaseAddress(app);

    using HttpClient anonClient = CreateClient(baseAddress);
    using HttpClient limitedClient = CreateClient(baseAddress, limitedSession);
    using HttpClient adminClient = CreateClient(baseAddress, adminSession);
    using HttpClient admin2Client = CreateClient(baseAddress, admin2Session);

    // ========================================================================
    // 1. AUTHENTICATION & AUTHORIZATION OVER HTTP
    // ========================================================================
    Console.WriteLine("=== 1. Authentication & Authorization ===");
    Check((await anonClient.GetAsync("api/inventory/locations")).StatusCode == HttpStatusCode.Unauthorized,
        "Anonymous GET /api/inventory/locations returns 401");
    Check((await anonClient.PostAsJsonAsync("api/inventory/stock-in", new { })).StatusCode == HttpStatusCode.Unauthorized,
        "Anonymous POST /api/inventory/stock-in returns 401");
    Check((await anonClient.PostAsJsonAsync("api/inventory/transfer", new { })).StatusCode == HttpStatusCode.Unauthorized,
        "Anonymous POST /api/inventory/transfer returns 401");
    Check((await anonClient.PostAsJsonAsync("api/products/fast-add", new { })).StatusCode == HttpStatusCode.Unauthorized,
        "Anonymous POST /api/products/fast-add returns 401");
    var sampleDatasetReq = new
    {
        reportKind = "inventory-on-hand",
        rangeStart = DateTimeOffset.UtcNow.AddDays(-1).ToString("O"),
        rangeEnd = DateTimeOffset.UtcNow.ToString("O"),
        registrationScopeCode = "LOCAL_SINGLE_STORE"
    };

    Check((await anonClient.PostAsJsonAsync("api/production-reports/dataset", sampleDatasetReq)).StatusCode == HttpStatusCode.Unauthorized,
        "Anonymous POST /api/production-reports/dataset returns 401");
    Check((await anonClient.GetAsync("api/owner-analytics/payment-mix")).StatusCode == HttpStatusCode.Unauthorized,
        "Anonymous GET /api/owner-analytics/payment-mix returns 401");

    Check((await limitedClient.PostAsJsonAsync("api/inventory/stock-in", new { })).StatusCode == HttpStatusCode.Forbidden,
        "Limited user POST /api/inventory/stock-in returns 403");
    Check((await limitedClient.PostAsJsonAsync("api/inventory/transfer", new { })).StatusCode == HttpStatusCode.Forbidden,
        "Limited user POST /api/inventory/transfer returns 403");
    Check((await limitedClient.PostAsJsonAsync("api/products/fast-add", new { })).StatusCode == HttpStatusCode.Forbidden,
        "Limited user POST /api/products/fast-add returns 403");
    Check((await limitedClient.PostAsJsonAsync("api/production-reports/dataset", sampleDatasetReq)).StatusCode == HttpStatusCode.Forbidden,
        "Limited user POST /api/production-reports/dataset returns 403");
    Check((await limitedClient.GetAsync("api/owner-analytics/payment-mix")).StatusCode == HttpStatusCode.Forbidden,
        "Limited user GET /api/owner-analytics/payment-mix returns 403");

    // ========================================================================
    // 2. GM-01 OVER HTTP: Locations, Fast Add, Stock-In, Transfer
    // ========================================================================
    Console.WriteLine("=== 2. GM-01 Over HTTP ===");
    var locResp = await adminClient.GetAsync("api/inventory/locations");
    Check(locResp.StatusCode == HttpStatusCode.OK, "Admin GET /api/inventory/locations returns 200");
    string locJson = await locResp.Content.ReadAsStringAsync();
    Check(locJson.Contains("MAIN-STORE", StringComparison.Ordinal) && locJson.Contains("WAREHOUSE", StringComparison.Ordinal),
        "GET /api/inventory/locations includes MAIN-STORE and WAREHOUSE");

    // Fast Add to WAREHOUSE (50 units)
    var fastAddResp = await adminClient.PostAsJsonAsync("api/products/fast-add", new
    {
        productName = "Host QA Wrench",
        barcode = "4809990001112",
        unitId = Guid.Parse(pieceUnitId),
        sellingPrice = 150.00m,
        initialStockQuantity = 50m,
        locationId = warehouseId
    });
    string fastAddBody = await fastAddResp.Content.ReadAsStringAsync();
    Check(fastAddResp.StatusCode == HttpStatusCode.Created || fastAddResp.StatusCode == HttpStatusCode.OK,
        $"POST /api/products/fast-add succeeds (status: {fastAddResp.StatusCode}, body: {fastAddBody})");

    Guid productId;
    using (var doc = JsonDocument.Parse(fastAddBody))
    {
        productId = doc.RootElement.GetProperty("product").GetProperty("id").GetGuid();
    }

    // Stock-In 10 units to MAIN-STORE
    var stockInResp = await adminClient.PostAsJsonAsync("api/inventory/stock-in", new
    {
        productId,
        quantity = 10m,
        reason = "Host QA shop opening stock",
        reference = "HOST-SI-001",
        locationId = shopId
    });
    Check(stockInResp.StatusCode == HttpStatusCode.OK,
        $"POST /api/inventory/stock-in succeeds (status: {stockInResp.StatusCode})");

    // Transfer 20 units from WAREHOUSE -> MAIN-STORE
    var transferResp = await adminClient.PostAsJsonAsync("api/inventory/transfer", new
    {
        requestId = Guid.NewGuid(),
        productId,
        sourceLocationId = warehouseId,
        destinationLocationId = shopId,
        quantity = 20m,
        reason = "Host QA replenishment"
    });
    Check(transferResp.StatusCode == HttpStatusCode.OK,
        $"POST /api/inventory/transfer succeeds (status: {transferResp.StatusCode})");

    // Verify persisted buckets after HTTP operations: Shop=30, Warehouse=30, Consolidated=60
    using (var conn = composition.ConnectionFactory.CreateConnection())
    {
        conn.Open();
        long Scalar(string sql)
        {
            using var c = conn.CreateCommand();
            c.CommandText = sql;
            c.Parameters.AddWithValue("$p", productId.ToString("D"));
            c.Parameters.AddWithValue("$shop", shopId.ToString("D"));
            c.Parameters.AddWithValue("$wh", warehouseId.ToString("D"));
            return Convert.ToInt64(c.ExecuteScalar());
        }

        Check(Scalar("SELECT stock_on_hand_x1000 FROM products WHERE id = $p;") == 60000,
            "Persisted consolidated stock_on_hand = 60 after HTTP Fast Add + Stock-In + Transfer");
        Check(Scalar("SELECT quantity_x1000 FROM product_stock_buckets WHERE product_id = $p AND location_id = $shop;") == 30000,
            "Persisted MAIN-STORE bucket = 30");
        Check(Scalar("SELECT quantity_x1000 FROM product_stock_buckets WHERE product_id = $p AND location_id = $wh;") == 30000,
            "Persisted WAREHOUSE bucket = 30");
        Check(Scalar("SELECT COUNT(*) FROM stock_transfers WHERE product_id = $p;") == 1,
            "Persisted stock_transfers audit record = 1");
    }

    // ========================================================================
    // 3. GM-02 OVER HTTP: Filtered Preview, CSV/PDF Downloads, Session Isolation
    // ========================================================================
    Console.WriteLine("=== 3. GM-02 Over HTTP ===");
    string rangeStart = DateTimeOffset.UtcNow.AddDays(-1).ToString("O");
    string rangeEnd = DateTimeOffset.UtcNow.ToString("O");

    var datasetResp = await adminClient.PostAsJsonAsync("api/production-reports/dataset", new
    {
        reportKind = "inventory-on-hand",
        rangeStart,
        rangeEnd,
        registrationScopeCode = "LOCAL_SINGLE_STORE",
        productSearch = "4809990001112"
    });
    string datasetBody = await datasetResp.Content.ReadAsStringAsync();
    Check(datasetResp.StatusCode == HttpStatusCode.OK,
        $"POST /api/production-reports/dataset returns 200 (status: {datasetResp.StatusCode}, body: {datasetBody})");

    string previewHash;
    using (var doc = JsonDocument.Parse(datasetBody))
    {
        previewHash = doc.RootElement.GetProperty("datasetSha256").GetString() ?? "";
        var rows = doc.RootElement.GetProperty("rows");
        Check(rows.GetArrayLength() == 1, "Filtered inventory-on-hand dataset returns exactly 1 matching product");
        Check(rows[0].GetProperty("values").GetProperty("shopQuantity").GetString() == "30",
            "Filtered inventory-on-hand reports shopQuantity = 30");
        Check(rows[0].GetProperty("values").GetProperty("warehouseQuantity").GetString() == "30",
            "Filtered inventory-on-hand reports warehouseQuantity = 30");
    }
    Check(previewHash.Length == 64, "Dataset returns 64-char SHA256 preview hash");

    // CSV Download from preview
    var csvResp = await adminClient.PostAsJsonAsync("api/production-reports/export/csv", new
    {
        reportKind = "inventory-on-hand",
        previewDatasetSha256 = previewHash,
        rangeStart,
        rangeEnd,
        registrationScopeCode = "LOCAL_SINGLE_STORE",
        productSearch = "4809990001112"
    });
    string csvBody = await csvResp.Content.ReadAsStringAsync();
    Check(csvResp.StatusCode == HttpStatusCode.OK, $"POST /api/production-reports/export/csv returns 200 (status: {csvResp.StatusCode})");
    Check(csvResp.Content.Headers.ContentType?.MediaType == "text/csv",
        $"CSV Content-Type is text/csv (actual: {csvResp.Content.Headers.ContentType?.MediaType})");
    Check(csvResp.Content.Headers.ContentDisposition?.DispositionType == "attachment",
        "CSV Content-Disposition is attachment");
    Check(csvBody.Contains("4809990001112", StringComparison.Ordinal), "CSV export body contains filtered product barcode");

    // PDF Download from preview
    var pdfResp = await adminClient.PostAsJsonAsync("api/production-reports/export/pdf", new
    {
        reportKind = "inventory-on-hand",
        previewDatasetSha256 = previewHash,
        rangeStart,
        rangeEnd,
        registrationScopeCode = "LOCAL_SINGLE_STORE",
        productSearch = "4809990001112"
    });
    byte[] pdfBytes = await pdfResp.Content.ReadAsByteArrayAsync();
    Check(pdfResp.StatusCode == HttpStatusCode.OK, $"POST /api/production-reports/export/pdf returns 200 (status: {pdfResp.StatusCode})");
    Check(pdfResp.Content.Headers.ContentType?.MediaType == "application/pdf",
        $"PDF Content-Type is application/pdf (actual: {pdfResp.Content.Headers.ContentType?.MediaType})");
    Check(pdfResp.Content.Headers.ContentDisposition?.DispositionType == "attachment",
        "PDF Content-Disposition is attachment");
    Check(pdfBytes.Length > 100 && Encoding.ASCII.GetString(pdfBytes, 0, 5) == "%PDF-",
        "PDF export body is a valid %PDF- document");

    // Session Isolation: admin2 cannot export admin1's cached previewHash
    var crossSessionResp = await admin2Client.PostAsJsonAsync("api/production-reports/export/csv", new
    {
        reportKind = "inventory-on-hand",
        previewDatasetSha256 = previewHash,
        rangeStart,
        rangeEnd,
        registrationScopeCode = "LOCAL_SINGLE_STORE",
        productSearch = "4809990001112"
    });
    Check(crossSessionResp.StatusCode != HttpStatusCode.OK,
        $"Cross-session preview export is rejected (status: {crossSessionResp.StatusCode})");

    // ========================================================================
    // 4. GM-03 OVER HTTP: Payment Mix, Void Exclusion, Credit/AR CSV Export
    // ========================================================================
    Console.WriteLine("=== 4. GM-03 Over HTTP ===");
    using (var conn = composition.ConnectionFactory.CreateConnection())
    {
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO sales
                (id, receipt_no, sale_date, cashier_user_id, status, subtotal_cents,
                 total_cents, amount_paid_cents, change_cents, balance_due_cents, created_at)
            VALUES
                ($sCash, 'HOST-RCP-001', $now, $actor, $stCompleted, 15000, 15000, 20000, 5000, 0, $now),
                ($sGcash, 'HOST-RCP-002', $now, $actor, $stCompleted, 25000, 25000, 25000, 0, 0, $now),
                ($sCredit, 'HOST-RCP-003', $now, $actor, $stCompleted, 30000, 30000, 0, 0, 30000, $now),
                ($sVoid, 'HOST-RCP-004', $now, $actor, $stVoided, 99000, 99000, 99000, 0, 0, $now);

            INSERT INTO payments (id, sale_id, method, amount_cents, paid_at)
            VALUES
                ($pCash, $sCash, $mCash, 20000, $now),
                ($pGcash, $sGcash, $mGcash, 25000, $now),
                ($pVoid, $sVoid, $mGcash, 99000, $now);
            """;
        cmd.Parameters.AddWithValue("$stCompleted", (int)SaleStatus.Completed);
        cmd.Parameters.AddWithValue("$stVoided", (int)SaleStatus.Voided);
        cmd.Parameters.AddWithValue("$mCash", (int)PaymentMethod.Cash);
        cmd.Parameters.AddWithValue("$mGcash", (int)PaymentMethod.GCash);
        cmd.Parameters.AddWithValue("$sCash", Guid.NewGuid().ToString("D"));
        cmd.Parameters.AddWithValue("$sGcash", Guid.NewGuid().ToString("D"));
        cmd.Parameters.AddWithValue("$sCredit", Guid.NewGuid().ToString("D"));
        cmd.Parameters.AddWithValue("$sVoid", Guid.NewGuid().ToString("D"));
        cmd.Parameters.AddWithValue("$pCash", Guid.NewGuid().ToString("D"));
        cmd.Parameters.AddWithValue("$pGcash", Guid.NewGuid().ToString("D"));
        cmd.Parameters.AddWithValue("$pVoid", Guid.NewGuid().ToString("D"));
        cmd.Parameters.AddWithValue("$actor", adminId.ToString("D"));
        cmd.Parameters.AddWithValue("$now", now);
        cmd.ExecuteNonQuery();
    }

    var mixResp = await adminClient.GetAsync($"api/owner-analytics/payment-mix?from={today}&to={today}");
    string mixBody = await mixResp.Content.ReadAsStringAsync();
    Check(mixResp.StatusCode == HttpStatusCode.OK, $"GET /api/owner-analytics/payment-mix returns 200 (status: {mixResp.StatusCode})");
    Check(!mixBody.Contains("99000", StringComparison.Ordinal), "Payment Mix excludes voided sale amount");

    var salesCsvResp = await adminClient.GetAsync($"api/owner-analytics/export/sales.csv?from={today}&to={today}");
    string salesCsvBody = await salesCsvResp.Content.ReadAsStringAsync();
    Check(salesCsvResp.StatusCode == HttpStatusCode.OK, "GET /api/owner-analytics/export/sales.csv returns 200");
    Check(salesCsvResp.Content.Headers.ContentType?.MediaType == "text/csv", "Sales CSV Content-Type is text/csv");
    Check(salesCsvBody.Contains("HOST-RCP-001", StringComparison.Ordinal) && salesCsvBody.Contains("HOST-RCP-002", StringComparison.Ordinal),
        "Sales CSV includes completed Cash and GCash receipts");
    Check(salesCsvBody.Contains("HOST-RCP-003", StringComparison.Ordinal),
        "Sales CSV includes completed Credit/AR receipt");
    Check(salesCsvBody.Contains("HOST-RCP-004", StringComparison.Ordinal),
        "Unfiltered Sales CSV retains audit row for voided receipt HOST-RCP-004");

    var gcashCsvResp = await adminClient.GetAsync($"api/owner-analytics/export/sales.csv?from={today}&to={today}&paymentMethod=GCash");
    string gcashCsvBody = await gcashCsvResp.Content.ReadAsStringAsync();
    Check(gcashCsvResp.StatusCode == HttpStatusCode.OK, "GET /api/owner-analytics/export/sales.csv?paymentMethod=GCash returns 200");
    Check(gcashCsvBody.Contains("HOST-RCP-002", StringComparison.Ordinal), "GCash-filtered sales CSV includes completed GCash receipt HOST-RCP-002");
    Check(!gcashCsvBody.Contains("HOST-RCP-004", StringComparison.Ordinal), "GCash-filtered sales CSV excludes voided receipt HOST-RCP-004");

    var arCsvResp = await adminClient.GetAsync($"api/owner-analytics/export/sales.csv?from={today}&to={today}&paymentMethod=AccountsReceivable");
    string arCsvBody = await arCsvResp.Content.ReadAsStringAsync();
    Check(arCsvResp.StatusCode == HttpStatusCode.OK, "GET /api/owner-analytics/export/sales.csv?paymentMethod=AccountsReceivable returns 200");
    Check(arCsvBody.Contains("HOST-RCP-003", StringComparison.Ordinal), "AR-filtered sales CSV includes credit receipt HOST-RCP-003");
    Check(!arCsvBody.Contains("HOST-RCP-001", StringComparison.Ordinal), "AR-filtered sales CSV excludes cash receipt HOST-RCP-001");

    Console.WriteLine($"ALL {checks} INTEGRATED HOST HTTP CHECKS PASSED");
    testsSucceeded = true;
}
finally
{
    if (app is not null)
    {
        try
        {
            await app.StopAsync();
            await app.DisposeAsync();
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"ERROR: Failed to stop/dispose host: {ex.Message}");
            if (testsSucceeded)
                Environment.ExitCode = 1;
        }
    }

    SqliteConnection.ClearAllPools();
    try
    {
        if (Directory.Exists(root))
            Directory.Delete(root, recursive: true);

        if (!Directory.Exists(root))
            Console.WriteLine($"Disposable host fixture cleaned up: {root}");
        else
        {
            Console.Error.WriteLine($"ERROR: Disposable host fixture still exists after delete: {root}");
            if (testsSucceeded)
                Environment.ExitCode = 1;
        }
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine($"ERROR: Failed to clean up disposable host fixture {root}: {ex.Message}");
        if (testsSucceeded)
            Environment.ExitCode = 1;
    }
}

sealed class HostQaFontResolver : PdfSharp.Fonts.IFontResolver
{
    private static readonly string[] FallbackPaths =
    {
        "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf",
        "/usr/share/fonts/truetype/liberation/LiberationSans-Regular.ttf",
        "/usr/share/fonts/truetype/freefont/FreeSans.ttf"
    };

    public PdfSharp.Fonts.FontResolverInfo ResolveTypeface(string familyName, bool isBold, bool isItalic)
    {
        string face = isBold && isItalic ? "BOLDITALIC"
            : isBold ? "BOLD"
            : isItalic ? "ITALIC"
            : "REGULAR";
        return new PdfSharp.Fonts.FontResolverInfo(face);
    }

    public byte[] GetFont(string faceName)
    {
        string? envPath = Environment.GetEnvironmentVariable("GM_PDF_" + faceName);
        if (!string.IsNullOrWhiteSpace(envPath) && File.Exists(envPath))
            return File.ReadAllBytes(envPath);

        string? fallback = FallbackPaths.FirstOrDefault(File.Exists);
        if (fallback is not null)
            return File.ReadAllBytes(fallback);

        throw new InvalidOperationException($"No Linux TTF font found for {faceName}.");
    }
}

sealed class HostQaLicenseService : ILocalLicenseService
{
    public Task<LocalLicenseValidationResult> GetStatusAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(new LocalLicenseValidationResult(
            LicenseStatus.Licensed,
            LicenseEdition.Local,
            LicenseFeatures.AllList,
            ExpiresAt: null,
            DaysRemaining: null,
            MachineMatched: true,
            Message: "GM-R1 integrated host QA test license",
            SourcePath: "test",
            ValidationTimestamp: DateTimeOffset.UtcNow,
            LicenseType: LicenseType.Host));

    public Task<LocalLicenseInstallResponse> InstallAsync(LocalLicenseInstallRequest request, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task<bool> HasFeatureAsync(string feature, CancellationToken cancellationToken = default) =>
        Task.FromResult(true);
}
