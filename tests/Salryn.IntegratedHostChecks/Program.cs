using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;
using Salryn.Api.Local;
using Salryn.Api.Local.Auth;
using Salryn.Composition.Local;
using Salryn.Core.Models;
using Salryn.Core.Security;
using Salryn.Core.Services.Licensing;
using Salryn.Infrastructure.Data.Bootstrap;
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

static HttpClient CreateClient(Uri baseAddress, string? sessionCookie = null)
{
    var client = new HttpClient(new HttpClientHandler { UseCookies = false })
    {
        BaseAddress = baseAddress
    };
    if (!string.IsNullOrWhiteSpace(sessionCookie))
    {
        client.DefaultRequestHeaders.Add("Cookie", sessionCookie);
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

    // Bootstrap real Admin account for /api/auth/login (no union-of-permissions shortcut)
    var bootstrap = composition.DatabaseInitialization.CreateFirstAdmin(
        new AdminBootstrapRequest(
            StoreName: "Host QA General Merchandise",
            BusinessName: "Host QA GM Corp",
            Address: "123 QA St",
            ContactNumber: "09170000000",
            Tin: "000-000-000-000",
            ReceiptWidthMm: 80,
            AdminUsername: "host-admin-1",
            AdminDisplayName: "Host Admin 1",
            AdminPassword: "HostQaPassword123!"));
    Check(bootstrap.IsSuccess, "First Admin bootstrapped for real /api/auth/login");
    Guid adminId = bootstrap.Value.AdminUserId;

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
                ($a2, 'host-admin-2', 'Host Admin 2', 'synthetic', $adminRole, 1, $now),
                ($lim, 'host-limited', 'Host Limited', 'synthetic', $adminRole, 1, $now);
            """;
        cmd.Parameters.AddWithValue("$a2", admin2Id.ToString("D"));
        cmd.Parameters.AddWithValue("$lim", limitedId.ToString("D"));
        cmd.Parameters.AddWithValue("$adminRole", DefaultSeedData.AdminRoleId);
        cmd.Parameters.AddWithValue("$now", now);
        cmd.ExecuteNonQuery();
    }

    // Exact seeded Admin role permissions (NOT union across all roles)
    string[] adminRolePermissions = DefaultSeedData.RolePermissions
        .Where(rp => string.Equals(rp.RoleId, DefaultSeedData.AdminRoleId, StringComparison.OrdinalIgnoreCase))
        .Select(rp => rp.Permission)
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .ToArray();

    var sessionStore = new InMemoryLocalApiSessionStore();
    var admin2Session = sessionStore.Create(new AuthenticatedUserReadModel(
        admin2Id, "host-admin-2", "Host Admin 2", "Admin", UserStatus.Active, adminRolePermissions));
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

    // ========================================================================
    // 1. REAL /api/auth/login & RBAC OVER HTTP
    // ========================================================================
    Console.WriteLine("=== 1. Real /api/auth/login & RBAC ===");
    var badLoginResp = await anonClient.PostAsJsonAsync("api/auth/login", new
    {
        username = "host-admin-1",
        password = "WrongPassword!"
    });
    Check(badLoginResp.StatusCode == HttpStatusCode.Unauthorized,
        $"Invalid password on POST /api/auth/login returns 401 (actual: {badLoginResp.StatusCode})");

    var loginResp = await anonClient.PostAsJsonAsync("api/auth/login", new
    {
        username = "host-admin-1",
        password = "HostQaPassword123!"
    });
    Check(loginResp.StatusCode == HttpStatusCode.OK,
        $"Valid POST /api/auth/login returns 200 (actual: {loginResp.StatusCode})");
    string? setCookie = loginResp.Headers.TryGetValues("Set-Cookie", out var cookieValues)
        ? cookieValues.FirstOrDefault(v => v.StartsWith(LocalApiSessionService.SessionCookieName + "=", StringComparison.Ordinal))
        : null;
    Check(!string.IsNullOrWhiteSpace(setCookie), "POST /api/auth/login issues salryn.sid cookie");
    string adminCookie = setCookie!.Split(';', 2)[0];

    using HttpClient adminClient = CreateClient(baseAddress, adminCookie);
    using HttpClient admin2Client = CreateClient(baseAddress, $"{LocalApiSessionService.SessionCookieName}={admin2Session.SessionId}");
    using HttpClient limitedClient = CreateClient(baseAddress, $"{LocalApiSessionService.SessionCookieName}={limitedSession.SessionId}");

    var sampleDatasetReq = new
    {
        reportKind = "inventory-on-hand",
        rangeStart = DateTimeOffset.UtcNow.AddDays(-1).ToString("O"),
        rangeEnd = DateTimeOffset.UtcNow.ToString("O"),
        registrationScopeCode = "LOCAL_SINGLE_STORE"
    };

    Check((await anonClient.GetAsync("api/inventory/locations")).StatusCode == HttpStatusCode.Unauthorized,
        "Anonymous GET /api/inventory/locations returns 401");
    Check((await anonClient.PostAsJsonAsync("api/inventory/stock-in", new { })).StatusCode == HttpStatusCode.Unauthorized,
        "Anonymous POST /api/inventory/stock-in returns 401");
    Check((await anonClient.PostAsJsonAsync("api/inventory/transfer", new { })).StatusCode == HttpStatusCode.Unauthorized,
        "Anonymous POST /api/inventory/transfer returns 401");
    Check((await anonClient.PostAsJsonAsync("api/products/fast-add", new { })).StatusCode == HttpStatusCode.Unauthorized,
        "Anonymous POST /api/products/fast-add returns 401");
    Check((await anonClient.PostAsJsonAsync("api/checkout", new { lines = Array.Empty<object>(), payments = Array.Empty<object>() })).StatusCode == HttpStatusCode.Unauthorized,
        "Anonymous POST /api/checkout returns 401");
    Check((await anonClient.PostAsJsonAsync($"api/sales/{Guid.NewGuid()}/void", new { reason = "test" })).StatusCode == HttpStatusCode.Unauthorized,
        "Anonymous POST /api/sales/{id}/void returns 401");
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
    Check((await limitedClient.PostAsJsonAsync("api/checkout", new { lines = Array.Empty<object>(), payments = Array.Empty<object>() })).StatusCode == HttpStatusCode.Forbidden,
        "Limited user POST /api/checkout returns 403");
    Check((await limitedClient.PostAsJsonAsync($"api/sales/{Guid.NewGuid()}/void", new { reason = "test" })).StatusCode == HttpStatusCode.Forbidden,
        "Limited user POST /api/sales/{id}/void returns 403");
    Check((await limitedClient.PostAsJsonAsync("api/production-reports/dataset", sampleDatasetReq)).StatusCode == HttpStatusCode.Forbidden,
        "Limited user POST /api/production-reports/dataset returns 403");
    Check((await limitedClient.GetAsync("api/owner-analytics/payment-mix")).StatusCode == HttpStatusCode.Forbidden,
        "Limited user GET /api/owner-analytics/payment-mix returns 403");

    // ========================================================================
    // 2. GM-01 OVER HTTP: Locations, Fast Add, Stock-In, Transfer, Checkout & Void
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
        $"POST /api/products/fast-add succeeds (status: {fastAddResp.StatusCode})");

    Guid productId;
    using (var doc = JsonDocument.Parse(fastAddBody))
    {
        productId = doc.RootElement.GetProperty("product").GetProperty("id").GetGuid();
    }

    // Set reorder level = 100 so low-stock-reorder report includes this product
    using (var conn = composition.ConnectionFactory.CreateConnection())
    {
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE products SET reorder_level_x1000 = 100000 WHERE id = $p;";
        cmd.Parameters.AddWithValue("$p", productId.ToString("D"));
        cmd.ExecuteNonQuery();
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

    // Transfer 20 units from WAREHOUSE -> MAIN-STORE (Shop=30, Warehouse=30, Consolidated=60)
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

    long QueryProductScalar(string sql)
    {
        using var conn = composition.ConnectionFactory.CreateConnection();
        conn.Open();
        using var c = conn.CreateCommand();
        c.CommandText = sql;
        c.Parameters.AddWithValue("$p", productId.ToString("D"));
        c.Parameters.AddWithValue("$shop", shopId.ToString("D"));
        c.Parameters.AddWithValue("$wh", warehouseId.ToString("D"));
        return Convert.ToInt64(c.ExecuteScalar());
    }

    Check(QueryProductScalar("SELECT stock_on_hand_x1000 FROM products WHERE id = $p;") == 60000,
        "Persisted consolidated stock_on_hand = 60 after HTTP Fast Add + Stock-In + Transfer");
    Check(QueryProductScalar("SELECT quantity_x1000 FROM product_stock_buckets WHERE product_id = $p AND location_id = $shop;") == 30000,
        "Persisted MAIN-STORE bucket = 30");
    Check(QueryProductScalar("SELECT quantity_x1000 FROM product_stock_buckets WHERE product_id = $p AND location_id = $wh;") == 30000,
        "Persisted WAREHOUSE bucket = 30");
    Check(QueryProductScalar("SELECT COUNT(*) FROM stock_transfers WHERE product_id = $p;") == 1,
        "Persisted stock_transfers audit record = 1");

    // Open cashier shift for HTTP POS checkout
    var openShiftResp = await adminClient.PostAsJsonAsync("api/shift/open", new { openingCashCents = 10000L });
    Check(openShiftResp.StatusCode == HttpStatusCode.OK || openShiftResp.StatusCode == HttpStatusCode.Created,
        $"POST /api/shift/open succeeds (status: {openShiftResp.StatusCode})");

    // Shop-only checkout availability: requesting 35 units when Shop=30, Warehouse=30 (Consolidated=60) MUST be rejected
    var overShopResp = await adminClient.PostAsJsonAsync("api/checkout", new
    {
        lines = new[] { new { productId, quantityX1000 = 35000L } },
        payments = new[] { new { method = "Cash", amountCents = 525000L } },
        clientRequestId = Guid.NewGuid().ToString("D")
    });
    Check(overShopResp.StatusCode == HttpStatusCode.BadRequest || overShopResp.StatusCode == HttpStatusCode.Conflict,
        $"POST /api/checkout rejects 35 units when shop=30 and warehouse=30 (status: {overShopResp.StatusCode})");
    Check(QueryProductScalar("SELECT quantity_x1000 FROM product_stock_buckets WHERE product_id = $p AND location_id = $shop;") == 30000,
        "Rejected over-shop checkout preserves MAIN-STORE bucket = 30");
    Check(QueryProductScalar("SELECT quantity_x1000 FROM product_stock_buckets WHERE product_id = $p AND location_id = $wh;") == 30000,
        "Rejected over-shop checkout preserves WAREHOUSE bucket = 30");

    // Valid HTTP checkout: 5 units from Shop (5 * PHP 150 = PHP 750 = 75000 cents)
    var checkoutResp = await adminClient.PostAsJsonAsync("api/checkout", new
    {
        lines = new[] { new { productId, quantityX1000 = 5000L } },
        payments = new[] { new { method = "Cash", amountCents = 75000L } },
        clientRequestId = Guid.NewGuid().ToString("D")
    });
    string checkoutBody = await checkoutResp.Content.ReadAsStringAsync();
    Check(checkoutResp.StatusCode == HttpStatusCode.OK || checkoutResp.StatusCode == HttpStatusCode.Created,
        $"POST /api/checkout succeeds for 5 shop units (status: {checkoutResp.StatusCode})");

    Guid checkedOutSaleId;
    using (var doc = JsonDocument.Parse(checkoutBody))
    {
        checkedOutSaleId = Guid.Parse(doc.RootElement.GetProperty("checkout").GetProperty("saleId").GetString()!);
    }

    Check(QueryProductScalar("SELECT quantity_x1000 FROM product_stock_buckets WHERE product_id = $p AND location_id = $shop;") == 25000,
        "HTTP checkout deducts 5 units from MAIN-STORE (30 -> 25)");
    Check(QueryProductScalar("SELECT quantity_x1000 FROM product_stock_buckets WHERE product_id = $p AND location_id = $wh;") == 30000,
        "HTTP checkout leaves WAREHOUSE untouched (30)");
    Check(QueryProductScalar("SELECT stock_on_hand_x1000 FROM products WHERE id = $p;") == 55000,
        "HTTP checkout updates consolidated stock_on_hand to 55");

    // Void the checked-out sale over HTTP and verify restoration to MAIN-STORE
    var voidResp = await adminClient.PostAsJsonAsync($"api/sales/{checkedOutSaleId}/void", new
    {
        reason = "Host QA void location restoration"
    });
    string voidBody = await voidResp.Content.ReadAsStringAsync();
    Check(voidResp.StatusCode == HttpStatusCode.OK,
        $"POST /api/sales/{{id}}/void succeeds (status: {voidResp.StatusCode})");
    using (var doc = JsonDocument.Parse(voidBody))
    {
        Check(doc.RootElement.GetProperty("reversalMovementCount").GetInt32() >= 1,
            "Sale void records reversal stock movement");
    }
    Check(QueryProductScalar("SELECT quantity_x1000 FROM product_stock_buckets WHERE product_id = $p AND location_id = $shop;") == 30000,
        "HTTP sale void restores 5 units to original MAIN-STORE location (25 -> 30)");
    Check(QueryProductScalar("SELECT quantity_x1000 FROM product_stock_buckets WHERE product_id = $p AND location_id = $wh;") == 30000,
        "HTTP sale void leaves WAREHOUSE untouched (30)");
    Check(QueryProductScalar("SELECT stock_on_hand_x1000 FROM products WHERE id = $p;") == 60000,
        "HTTP sale void restores consolidated stock_on_hand to 60");

    // ========================================================================
    // 3. GM-02 OVER HTTP: All 3 Report Kinds, CSV/PDF Structure, Strict 409 Isolation
    // ========================================================================
    Console.WriteLine("=== 3. GM-02 Over HTTP (All 3 Report Kinds) ===");
    string rangeStart = DateTimeOffset.UtcNow.AddDays(-1).ToString("O");
    string rangeEnd = DateTimeOffset.UtcNow.AddMinutes(5).ToString("O");

    string? firstPreviewHash = null;
    foreach (string reportKind in new[] { "inventory-on-hand", "stock-movement", "low-stock-reorder" })
    {
        var dsResp = await adminClient.PostAsJsonAsync("api/production-reports/dataset", new
        {
            reportKind,
            rangeStart,
            rangeEnd,
            registrationScopeCode = "LOCAL_SINGLE_STORE",
            productSearch = "4809990001112"
        });
        string dsBody = await dsResp.Content.ReadAsStringAsync();
        Check(dsResp.StatusCode == HttpStatusCode.OK,
            $"POST /api/production-reports/dataset ({reportKind}) returns 200 (status: {dsResp.StatusCode})");

        string previewHash;
        using (var doc = JsonDocument.Parse(dsBody))
        {
            previewHash = doc.RootElement.GetProperty("datasetSha256").GetString() ?? "";
            var rows = doc.RootElement.GetProperty("rows");
            Check(rows.GetArrayLength() >= 1, $"Filtered {reportKind} dataset returns >= 1 row (actual: {rows.GetArrayLength()})");
            if (reportKind == "inventory-on-hand")
            {
                Check(rows[0].GetProperty("values").GetProperty("shopQuantity").GetString() == "30",
                    "inventory-on-hand reports shopQuantity = 30");
                Check(rows[0].GetProperty("values").GetProperty("warehouseQuantity").GetString() == "30",
                    "inventory-on-hand reports warehouseQuantity = 30");
            }
        }
        Check(previewHash.Length == 64, $"{reportKind} dataset returns 64-char SHA256 preview hash");
        firstPreviewHash ??= previewHash;

        // CSV Download
        var csvResp = await adminClient.PostAsJsonAsync("api/production-reports/export/csv", new
        {
            reportKind,
            previewDatasetSha256 = previewHash,
            rangeStart,
            rangeEnd,
            registrationScopeCode = "LOCAL_SINGLE_STORE",
            productSearch = "4809990001112"
        });
        string csvBody = await csvResp.Content.ReadAsStringAsync();
        Check(csvResp.StatusCode == HttpStatusCode.OK, $"POST /api/production-reports/export/csv ({reportKind}) returns 200");
        Check(csvResp.Content.Headers.ContentType?.MediaType == "text/csv", $"{reportKind} CSV Content-Type is text/csv");
        Check(csvResp.Content.Headers.ContentDisposition?.DispositionType == "attachment", $"{reportKind} CSV Content-Disposition is attachment");
        Check(csvResp.Headers.TryGetValues("X-Salryn-Dataset-Sha256", out var csvSha) && csvSha.FirstOrDefault() == previewHash,
            $"{reportKind} CSV X-Salryn-Dataset-Sha256 matches preview hash");
        Check(csvBody.Contains("4809990001112", StringComparison.Ordinal) || csvBody.Contains("Host QA Wrench", StringComparison.Ordinal),
            $"{reportKind} CSV body contains filtered product identity");

        // PDF Download + structural PdfSharp validation
        var pdfResp = await adminClient.PostAsJsonAsync("api/production-reports/export/pdf", new
        {
            reportKind,
            previewDatasetSha256 = previewHash,
            rangeStart,
            rangeEnd,
            registrationScopeCode = "LOCAL_SINGLE_STORE",
            productSearch = "4809990001112"
        });
        byte[] pdfBytes = await pdfResp.Content.ReadAsByteArrayAsync();
        Check(pdfResp.StatusCode == HttpStatusCode.OK, $"POST /api/production-reports/export/pdf ({reportKind}) returns 200");
        Check(pdfResp.Content.Headers.ContentType?.MediaType == "application/pdf", $"{reportKind} PDF Content-Type is application/pdf");
        Check(pdfResp.Content.Headers.ContentDisposition?.DispositionType == "attachment", $"{reportKind} PDF Content-Disposition is attachment");
        Check(pdfResp.Headers.TryGetValues("X-Salryn-Dataset-Sha256", out var pdfSha) && pdfSha.FirstOrDefault() == previewHash,
            $"{reportKind} PDF X-Salryn-Dataset-Sha256 matches preview hash");
        Check(pdfBytes.Length > 100 && Encoding.ASCII.GetString(pdfBytes, 0, 5) == "%PDF-",
            $"{reportKind} PDF starts with %PDF-");

        using var pdfStream = new MemoryStream(pdfBytes);
        using PdfDocument parsedPdf = PdfReader.Open(pdfStream, PdfDocumentOpenMode.Import);
        Check(parsedPdf.PageCount >= 1, $"{reportKind} PDF parses cleanly with >= 1 page (pages: {parsedPdf.PageCount})");
        Check(parsedPdf.Pages[0].Contents.Elements.Count > 0, $"{reportKind} PDF page 1 has non-empty content stream");
        Check(string.Equals(parsedPdf.Info.Subject, reportKind, StringComparison.Ordinal),
            $"{reportKind} PDF metadata Subject matches reportKind (actual: '{parsedPdf.Info.Subject}')");
    }

    // Strict 409 Conflict Session Isolation
    var crossSessionResp = await admin2Client.PostAsJsonAsync("api/production-reports/export/csv", new
    {
        reportKind = "inventory-on-hand",
        previewDatasetSha256 = firstPreviewHash,
        rangeStart,
        rangeEnd,
        registrationScopeCode = "LOCAL_SINGLE_STORE",
        productSearch = "4809990001112"
    });
    string crossSessionBody = await crossSessionResp.Content.ReadAsStringAsync();
    Check(crossSessionResp.StatusCode == HttpStatusCode.Conflict,
        $"Cross-session preview export returns exact 409 Conflict (actual: {crossSessionResp.StatusCode})");
    using (var doc = JsonDocument.Parse(crossSessionBody))
    {
        string errCode = doc.RootElement.TryGetProperty("code", out var cProp) ? cProp.GetString() ?? "" : "";
        Check(!string.IsNullOrWhiteSpace(errCode), $"Cross-session 409 response includes machine-readable error code (actual: '{errCode}')");
    }
    Check(!crossSessionBody.Contains("4809990001112", StringComparison.Ordinal),
        "Cross-session 409 response does not disclose preview product data");

    // ========================================================================
    // 4. GM-03 OVER HTTP: Parsed Payment Mix Totals, Void Exclusion, Credit/AR CSV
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

    using (var doc = JsonDocument.Parse(mixBody))
    {
        var rows = doc.RootElement.GetProperty("rows").EnumerateArray().ToList();

        long RowCents(string method) =>
            rows.Single(x => string.Equals(x.GetProperty("method").GetString(), method, StringComparison.Ordinal))
                .GetProperty("amountCents").GetInt64();

        long cashCents = RowCents("Cash received on sales (net of change)");
        long gcashCents = RowCents("GCash payments");
        long mayaCents = RowCents("Maya payments");
        long debitCents = RowCents("Debit card payments");
        long arCents = RowCents("Utang originated");
        long sumCents = rows.Sum(x => x.GetProperty("amountCents").GetInt64());

        Check(cashCents == 15000, $"Payment Mix net Cash = 15000 cents / PHP 150.00 (excludes change & voided checkout; actual: {cashCents})");
        Check(gcashCents == 25000, $"Payment Mix GCash = 25000 cents / PHP 250.00 (excludes voided 99000; actual: {gcashCents})");
        Check(mayaCents == 0, $"Payment Mix Maya = 0 cents (actual: {mayaCents})");
        Check(debitCents == 0, $"Payment Mix Debit = 0 cents (actual: {debitCents})");
        Check(arCents == 30000, $"Payment Mix Utang originated = 30000 cents / PHP 300.00 (actual: {arCents})");
        Check(sumCents == 70000, $"Payment Mix total = 70000 cents / PHP 700.00 (excludes voided 99000 & voided checkout 75000; actual: {sumCents})");
    }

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
