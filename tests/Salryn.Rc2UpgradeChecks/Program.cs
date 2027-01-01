using System.Text.Json;
using Microsoft.Data.Sqlite;
using Salryn.Composition.Local;
using Salryn.Core.Services.Reports;
using Salryn.Infrastructure.Data;
using Salryn.Infrastructure.Data.Initialization;
using Salryn.Infrastructure.Data.Migrations;
using Salryn.Infrastructure.Data.Seeding;
using Salryn.Infrastructure.Paths;

int checks = 0;

void Check(bool condition, string name)
{
    if (!condition)
        throw new Exception("FAIL: " + name);

    checks++;
    Console.WriteLine("PASS: " + name);
}

static IDatabaseMigration[] BuildMigrationsThrough(int maxVersion)
{
    IDatabaseMigration[] all =
    {
        new InitialSchemaMigration(),
        new BirMachineProfileSchemaMigration(),
        new BirOfficialDocumentSequenceSchemaMigration(),
        new BirElectronicJournalSchemaMigration(),
        new BirElectronicJournalSchemaHardeningMigration(),
        new BirZReadingSchemaMigration(),
        new BirElectronicJournalCorrectionEventSchemaMigration(),
        new ProductTaxClassificationSchemaMigration(),
        new DeploymentIdentitySchemaMigration(),
        new TerminalRegistrySchemaMigration(),
        new LanRemoteTransportSchemaMigration(),
        new TerminalCredentialHandshakeSchemaMigration(),
        new OfficialReceiptProfileSchemaMigration(),
        new OfficialDryRunPackageSchemaMigration(),
        new VatRegistrationModeSchemaMigration(),
        new OfficialDocumentLifecycleCompletionSchemaMigration(),
        new OfficialDocumentLifecycleAccountingSchemaMigration(),
        new StorePrinterModeSchemaMigration(),
        new WindowsPrinterNameSchemaMigration(),
        new StoreLogoBrandingSchemaMigration(),
        new RemotePosCheckoutRequestSchemaMigration(),
        new AccountsReceivableSchemaMigration(),
        new HostCheckoutRequestSchemaMigration(),
        new ReceivableCollectionRequestSchemaMigration(),
        new CashDrawerReconciliationSchemaMigration(),
        new CashDrawerCloseReplaySchemaMigration(),
        new SaleVoidAuditReconciliationMigration(),
        new ProcureToPaySchemaMigration(),
        new ProcureToPayR2HardeningMigration(),
        new CustomerOrdersAndQuotationsSchemaMigration(),
        new CustomerOrdersHardeningSchemaMigration(),
        new SupplierPaymentActualDisbursementDateMigration(),
        new GeneralMerchandiseUnitsExpansionMigration(),
        new WarehouseLocationMigration()
    };

    return all.Where(m => m.Version <= maxVersion).ToArray();
}

static FixtureInfo BuildPopulatedFixture(string label, int targetVersion, List<string> fixtureRoots)
{
    string root = Path.Combine(
        Path.GetTempPath(),
        $"salryn-rc2-upgrade-{label}-{Guid.NewGuid():N}");
    fixtureRoots.Add(root);

    DbPaths dbPaths = DbPaths.CreateDevelopment(root);
    SqliteConnectionFactory factory = new(dbPaths);

    MigrationRunner runner = new(factory, BuildMigrationsThrough(targetVersion));
    runner.RunPendingMigrations();

    DatabaseSeeder seeder = new(factory);
    if (targetVersion >= 33)
    {
        seeder.SeedDefaultData();
    }
    else
    {
        // For v32 pre-UOM fixture, seed roles/permissions/categories/brands/sequence
        // and only the original 8 legacy units so v33 actually expands 8 -> 34.
        seeder.SeedDefaultData();
        using var trimConn = factory.CreateConnection();
        trimConn.Open();
        using var trimCmd = trimConn.CreateCommand();
        trimCmd.CommandText = """
            DELETE FROM units
            WHERE name NOT IN ('Piece', 'Box', 'Pack', 'Kilogram', 'Gram', 'Liter', 'Milliliter', 'Meter');
            """;
        trimCmd.ExecuteNonQuery();
    }

    Guid actorId = Guid.NewGuid();
    Guid prodAllocated = Guid.NewGuid();
    Guid prodQuarantine = Guid.NewGuid();
    Guid prodHistoricalNoBuckets = Guid.NewGuid();
    Guid prodUnreconciled = Guid.NewGuid();

    string mainStoreId = "00000000-0000-0000-0000-000000000501";
    string quarantineId = "00000000-0000-0000-0000-000000000503";
    string createdAt = "2026-12-01T08:00:00.0000000+00:00";

    using (var conn = factory.CreateConnection())
    {
        conn.Open();
        SqlitePragma.Apply(conn);
        using var tx = conn.BeginTransaction();

        void Exec(string sql, params (string Key, object? Value)[] parameters)
        {
            using var cmd = conn.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = sql;
            foreach (var (k, v) in parameters)
                cmd.Parameters.AddWithValue(k, v ?? DBNull.Value);
            cmd.ExecuteNonQuery();
        }

        Exec("""
            INSERT INTO users (id, username, display_name, password_hash, role_id, status, created_at)
            VALUES ($id, 'rc2-operator', 'RC2 Operator', 'synthetic-hash',
                    (SELECT id FROM roles LIMIT 1), 1, $now);
            """, ("$id", actorId.ToString("D")), ("$now", createdAt));

        // 1. Allocated discrete product: 25 pcs in MAIN-STORE, cost 5000, sell 7500
        Exec("""
            INSERT INTO products
                (id, sku, barcode, name, unit_id, cost_price_cents, selling_price_cents,
                 stock_on_hand_x1000, reorder_level_x1000, track_stock, is_active, created_at)
            VALUES
                ($id, 'RC2-ALLOC', '4800000000011', 'RC2 Allocated Hammer',
                 (SELECT id FROM units WHERE name = 'Piece' LIMIT 1),
                 5000, 7500, 25000, 5000, 1, 1, $now);
            """, ("$id", prodAllocated.ToString("D")), ("$now", createdAt));

        Exec("""
            INSERT INTO product_stock_buckets
                (id, product_id, location_id, bucket_status, quantity_x1000, updated_at)
            VALUES
                ($id, $prod, $loc, 'Available', 25000, $now);
            """,
            ("$id", Guid.NewGuid().ToString("D")),
            ("$prod", prodAllocated.ToString("D")),
            ("$loc", mainStoreId),
            ("$now", createdAt));

        // 2. Decimal product with split Available (12.5 kg) + Quarantined (3.0 kg) = 15.5 kg
        Exec("""
            INSERT INTO products
                (id, sku, barcode, name, unit_id, cost_price_cents, selling_price_cents,
                 stock_on_hand_x1000, reorder_level_x1000, track_stock, is_active, created_at)
            VALUES
                ($id, 'RC2-QUAR', '4800000000028', 'RC2 Bulk Nails',
                 (SELECT id FROM units WHERE name = 'Kilogram' LIMIT 1),
                 12000, 18000, 15500, 4000, 1, 1, $now);
            """, ("$id", prodQuarantine.ToString("D")), ("$now", createdAt));

        Exec("""
            INSERT INTO product_stock_buckets
                (id, product_id, location_id, bucket_status, quantity_x1000, updated_at)
            VALUES
                ($id1, $prod, $shop, 'Available', 12500, $now),
                ($id2, $prod, $quar, 'Quarantined', 3000, $now);
            """,
            ("$id1", Guid.NewGuid().ToString("D")),
            ("$id2", Guid.NewGuid().ToString("D")),
            ("$prod", prodQuarantine.ToString("D")),
            ("$shop", mainStoreId),
            ("$quar", quarantineId),
            ("$now", createdAt));

        // 3. Historical stock WITHOUT location buckets (unknown location provenance)
        Exec("""
            INSERT INTO products
                (id, sku, barcode, name, unit_id, cost_price_cents, selling_price_cents,
                 stock_on_hand_x1000, reorder_level_x1000, track_stock, is_active, created_at)
            VALUES
                ($id, 'RC2-LEGACY', '4800000000035', 'RC2 Legacy Unallocated Box',
                 (SELECT id FROM units WHERE name = 'Box' LIMIT 1),
                 25000, 35000, 10000, 2000, 1, 1, $now);
            """, ("$id", prodHistoricalNoBuckets.ToString("D")), ("$now", createdAt));

        // 4. Unreconciled product: stock_on_hand=20, MAIN-STORE bucket=12 (8 unallocated)
        Exec("""
            INSERT INTO products
                (id, sku, barcode, name, unit_id, cost_price_cents, selling_price_cents,
                 stock_on_hand_x1000, reorder_level_x1000, track_stock, is_active, created_at)
            VALUES
                ($id, 'RC2-UNREC', '4800000000042', 'RC2 Unreconciled Pack',
                 (SELECT id FROM units WHERE name = 'Pack' LIMIT 1),
                 3000, 4500, 20000, 3000, 1, 1, $now);
            """, ("$id", prodUnreconciled.ToString("D")), ("$now", createdAt));

        Exec("""
            INSERT INTO product_stock_buckets
                (id, product_id, location_id, bucket_status, quantity_x1000, updated_at)
            VALUES
                ($id, $prod, $shop, 'Available', 12000, $now);
            """,
            ("$id", Guid.NewGuid().ToString("D")),
            ("$prod", prodUnreconciled.ToString("D")),
            ("$shop", mainStoreId),
            ("$now", createdAt));

        // Historical stock_movements (pre-v34: no location_id column)
        Exec("""
            INSERT INTO stock_movements
                (id, product_id, movement_type, qty_change_x1000, cost_price_cents,
                 reference_type, reason, user_id, created_at)
            VALUES
                ($m1, $p1, 1, 30000, 5000, 'InitialStock', 'RC2 opening stock', $actor, '2026-12-01T08:05:00.0000000+00:00'),
                ($m2, $p1, 3, -5000, 5000, 'Sale', 'RC2 historical sale', $actor, '2026-12-01T09:15:00.0000000+00:00'),
                ($m3, $p2, 1, 15500, 12000, 'Receiving', 'RC2 bulk delivery', $actor, '2026-12-01T10:00:00.0000000+00:00'),
                ($m4, $p3, 1, 10000, 25000, 'LegacyImport', 'Historical unallocated stock', $actor, '2026-12-01T10:30:00.0000000+00:00'),
                ($m5, $p4, 4, 20000, 3000, 'Adjustment', 'RC2 partial bucket discrepancy', $actor, '2026-12-01T11:00:00.0000000+00:00');
            """,
            ("$m1", Guid.NewGuid().ToString("D")),
            ("$m2", Guid.NewGuid().ToString("D")),
            ("$m3", Guid.NewGuid().ToString("D")),
            ("$m4", Guid.NewGuid().ToString("D")),
            ("$m5", Guid.NewGuid().ToString("D")),
            ("$p1", prodAllocated.ToString("D")),
            ("$p2", prodQuarantine.ToString("D")),
            ("$p3", prodHistoricalNoBuckets.ToString("D")),
            ("$p4", prodUnreconciled.ToString("D")),
            ("$actor", actorId.ToString("D")));

        tx.Commit();
    }

    return new FixtureInfo(
        root,
        dbPaths,
        factory,
        actorId,
        prodAllocated,
        prodQuarantine,
        prodHistoricalNoBuckets,
        prodUnreconciled);
}

static DbSnapshot CaptureSnapshot(SqliteConnectionFactory factory)
{
    using var conn = factory.CreateConnection();
    conn.Open();

    long ScalarLong(string sql)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        return Convert.ToInt64(cmd.ExecuteScalar());
    }

    bool HasColumn(string table, string column) =>
        ScalarLong($"SELECT COUNT(*) FROM pragma_table_info('{table}') WHERE name = '{column}';") > 0;

    bool HasTable(string table) =>
        ScalarLong($"SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = '{table}';") > 0;

    long maxVersion = ScalarLong("SELECT MAX(version) FROM schema_migrations;");
    long migrationCount = ScalarLong("SELECT COUNT(*) FROM schema_migrations;");
    long unitCount = ScalarLong("SELECT COUNT(*) FROM units;");
    long locationCount = ScalarLong("SELECT COUNT(*) FROM inventory_locations;");
    long warehouseCount = ScalarLong("SELECT COUNT(*) FROM inventory_locations WHERE code = 'WAREHOUSE' COLLATE NOCASE;");
    long productCount = ScalarLong("SELECT COUNT(*) FROM products;");
    long totalStockX1000 = ScalarLong("SELECT COALESCE(SUM(stock_on_hand_x1000), 0) FROM products;");
    long totalValuationCentsX1000 = ScalarLong("SELECT COALESCE(SUM(cost_price_cents * stock_on_hand_x1000), 0) FROM products;");
    long totalSellingValuationCentsX1000 = ScalarLong("SELECT COALESCE(SUM(selling_price_cents * stock_on_hand_x1000), 0) FROM products;");
    long bucketRowCount = ScalarLong("SELECT COUNT(*) FROM product_stock_buckets;");
    long bucketTotalX1000 = ScalarLong("SELECT COALESCE(SUM(quantity_x1000), 0) FROM product_stock_buckets;");
    long movementCount = ScalarLong("SELECT COUNT(*) FROM stock_movements;");
    long movementNetQtyX1000 = ScalarLong("SELECT COALESCE(SUM(qty_change_x1000), 0) FROM stock_movements;");
    bool hasMovementLocationCol = HasColumn("stock_movements", "location_id");
    long movementsWithLocation = hasMovementLocationCol
        ? ScalarLong("SELECT COUNT(*) FROM stock_movements WHERE location_id IS NOT NULL;")
        : 0;
    bool hasStockTransfersTable = HasTable("stock_transfers");

    return new DbSnapshot(
        maxVersion,
        migrationCount,
        unitCount,
        locationCount,
        warehouseCount,
        productCount,
        totalStockX1000,
        totalValuationCentsX1000,
        totalSellingValuationCentsX1000,
        bucketRowCount,
        bucketTotalX1000,
        movementCount,
        movementNetQtyX1000,
        hasMovementLocationCol,
        movementsWithLocation,
        hasStockTransfersTable);
}

static DetailedDbSnapshot CaptureDetailedSnapshot(SqliteConnectionFactory factory)
{
    var aggregate = CaptureSnapshot(factory);
    var products = new List<ProductRowSnapshot>();
    var movements = new List<StockMovementRowSnapshot>();
    var buckets = new List<StockBucketRowSnapshot>();

    using var conn = factory.CreateConnection();
    conn.Open();

    using (var cmd = conn.CreateCommand())
    {
        cmd.CommandText = """
            SELECT
                p.id,
                p.sku,
                p.barcode,
                p.name,
                p.description,
                p.category_id,
                p.brand_id,
                p.unit_id,
                u.name,
                p.supplier_id,
                p.cost_price_cents,
                p.selling_price_cents,
                p.wholesale_price_cents,
                p.stock_on_hand_x1000,
                p.reorder_level_x1000,
                p.track_stock,
                p.allow_discount,
                p.is_active,
                p.notes,
                p.tax_classification,
                p.created_at,
                p.updated_at
            FROM products p
            LEFT JOIN units u ON u.id = p.unit_id
            ORDER BY p.id;
            """;
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            products.Add(new ProductRowSnapshot(
                r.GetString(0),
                r.IsDBNull(1) ? null : r.GetString(1),
                r.IsDBNull(2) ? null : r.GetString(2),
                r.GetString(3),
                r.IsDBNull(4) ? null : r.GetString(4),
                r.IsDBNull(5) ? null : r.GetString(5),
                r.IsDBNull(6) ? null : r.GetString(6),
                r.GetString(7),
                r.IsDBNull(8) ? null : r.GetString(8),
                r.IsDBNull(9) ? null : r.GetString(9),
                r.IsDBNull(10) ? null : r.GetInt64(10),
                r.GetInt64(11),
                r.IsDBNull(12) ? null : r.GetInt64(12),
                r.GetInt64(13),
                r.GetInt64(14),
                r.GetInt32(15),
                r.GetInt32(16),
                r.GetInt32(17),
                r.IsDBNull(18) ? null : r.GetString(18),
                r.GetInt32(19),
                r.GetString(20),
                r.IsDBNull(21) ? null : r.GetString(21)));
        }
    }

    using (var cmd = conn.CreateCommand())
    {
        cmd.CommandText = aggregate.HasMovementLocationCol
            ? """
              SELECT
                  id, product_id, movement_type, qty_change_x1000, cost_price_cents,
                  reference_type, reference_id, reason, user_id, created_at, location_id
              FROM stock_movements
              ORDER BY id;
              """
            : """
              SELECT
                  id, product_id, movement_type, qty_change_x1000, cost_price_cents,
                  reference_type, reference_id, reason, user_id, created_at, NULL
              FROM stock_movements
              ORDER BY id;
              """;
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            movements.Add(new StockMovementRowSnapshot(
                r.GetString(0),
                r.GetString(1),
                r.GetInt32(2),
                r.GetInt64(3),
                r.IsDBNull(4) ? null : r.GetInt64(4),
                r.IsDBNull(5) ? null : r.GetString(5),
                r.IsDBNull(6) ? null : r.GetString(6),
                r.IsDBNull(7) ? null : r.GetString(7),
                r.GetString(8),
                r.GetString(9),
                r.IsDBNull(10) ? null : r.GetString(10)));
        }
    }

    using (var cmd = conn.CreateCommand())
    {
        cmd.CommandText = """
            SELECT
                b.id, b.product_id, b.location_id, l.code,
                b.bucket_status, b.quantity_x1000, b.updated_at
            FROM product_stock_buckets b
            LEFT JOIN inventory_locations l ON l.id = b.location_id
            ORDER BY b.id;
            """;
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            buckets.Add(new StockBucketRowSnapshot(
                r.GetString(0),
                r.GetString(1),
                r.GetString(2),
                r.IsDBNull(3) ? null : r.GetString(3),
                r.GetString(4),
                r.GetInt64(5),
                r.GetString(6)));
        }
    }

    return new DetailedDbSnapshot(aggregate, products, movements, buckets);
}

void AssertRowLevelPreservation(string label, DetailedDbSnapshot before, DetailedDbSnapshot after)
{
    Check(before.Products.Count == before.Aggregate.ProductCount,
        $"{label}: pre-snapshot product count matches base table ({before.Products.Count})");
    Check(after.Products.Count == after.Aggregate.ProductCount,
        $"{label}: post-snapshot product count matches base table ({after.Products.Count})");
    Check(after.Products.Count == before.Products.Count,
        $"{label}: product row count preserved ({after.Products.Count})");
    for (int i = 0; i < before.Products.Count; i++)
    {
        Check(after.Products[i].UnitName is not null,
            $"{label}: product {before.Products[i].Sku} ({before.Products[i].Id}) has valid unit reference");
        Check(after.Products[i] == before.Products[i],
            $"{label}: product row {before.Products[i].Sku} ({before.Products[i].Id}) preserved across all 21 persisted columns");
    }

    Check(before.Movements.Count == before.Aggregate.MovementCount,
        $"{label}: pre-snapshot stock_movements count matches base table ({before.Movements.Count})");
    Check(after.Movements.Count == after.Aggregate.MovementCount,
        $"{label}: post-snapshot stock_movements count matches base table ({after.Movements.Count})");
    Check(after.Movements.Count == before.Movements.Count,
        $"{label}: stock_movements row count preserved ({after.Movements.Count})");
    for (int i = 0; i < before.Movements.Count; i++)
    {
        Check(after.Movements[i] == before.Movements[i],
            $"{label}: stock_movement row {before.Movements[i].Id} ({before.Movements[i].ReferenceType}) preserved across all 11 persisted columns");
        Check(after.Movements[i].LocationId is null,
            $"{label}: historical stock_movement {before.Movements[i].Id} retains NULL location_id");
    }

    Check(before.Buckets.Count == before.Aggregate.BucketRowCount,
        $"{label}: pre-snapshot product_stock_buckets count matches base table ({before.Buckets.Count})");
    Check(after.Buckets.Count == after.Aggregate.BucketRowCount,
        $"{label}: post-snapshot product_stock_buckets count matches base table ({after.Buckets.Count})");
    Check(after.Buckets.Count == before.Buckets.Count,
        $"{label}: product_stock_buckets row count preserved ({after.Buckets.Count})");
    for (int i = 0; i < before.Buckets.Count; i++)
    {
        Check(after.Buckets[i].LocationCode is not null,
            $"{label}: bucket {before.Buckets[i].Id} has valid inventory_location reference");
        Check(after.Buckets[i] == before.Buckets[i],
            $"{label}: bucket row {before.Buckets[i].Id} ({before.Buckets[i].LocationCode}/{before.Buckets[i].BucketStatus}={before.Buckets[i].QuantityX1000}) preserved across all 6 persisted columns");
    }
}

static long ProductBucketCount(SqliteConnectionFactory factory, Guid productId)
{
    using var conn = factory.CreateConnection();
    conn.Open();
    using var cmd = conn.CreateCommand();
    cmd.CommandText = "SELECT COUNT(*) FROM product_stock_buckets WHERE product_id = $id;";
    cmd.Parameters.AddWithValue("$id", productId.ToString("D"));
    return Convert.ToInt64(cmd.ExecuteScalar());
}

var fixtureRoots = new List<string>();
bool testsSucceeded = false;

try
{
// ============================================================================
// SCENARIO 1: Successful populated RC2 (v33) -> v34 upgrade
// ============================================================================
Console.WriteLine("=== SCENARIO 1: Populated RC2 (v33) -> v34 Upgrade ===");
var s1 = BuildPopulatedFixture("s1-rc2-to-34", 33, fixtureRoots);
var s1DetailedBefore = CaptureDetailedSnapshot(s1.Factory);
var s1Before = s1DetailedBefore.Aggregate;

Check(s1Before.MaxVersion == 33, "S1 pre-upgrade max migration version is 33");
Check(s1Before.UnitCount == 34, "S1 pre-upgrade has 34 GM units");
Check(s1Before.WarehouseCount == 0, "S1 pre-upgrade has no WAREHOUSE location");
Check(!s1Before.HasMovementLocationCol, "S1 pre-upgrade stock_movements has no location_id column");
Check(!s1Before.HasStockTransfersTable, "S1 pre-upgrade has no stock_transfers table");
Check(ProductBucketCount(s1.Factory, s1.ProdHistoricalNoBuckets) == 0, "S1 pre-upgrade legacy product has 0 buckets");

var s1Comp = SalrynLocalComposition.Create(s1.DbPaths);
var s1Init = s1Comp.DatabaseInitialization.InitializeDatabase();
Check(s1Init.IsSuccess, "S1 InitializeDatabase upgrades RC2 to v34");

var s1DetailedAfter = CaptureDetailedSnapshot(s1.Factory);
var s1After = s1DetailedAfter.Aggregate;
AssertRowLevelPreservation("S1 RC2->v34", s1DetailedBefore, s1DetailedAfter);
Check(s1After.MaxVersion == 34, "S1 post-upgrade max migration version is 34");
Check(s1After.MigrationCount == 34, "S1 post-upgrade schema_migrations has 34 records");
Check(s1After.UnitCount == 34, "S1 post-upgrade preserves 34 GM units");
Check(s1After.WarehouseCount == 1, "S1 post-upgrade creates exactly 1 WAREHOUSE location");
Check(s1After.HasMovementLocationCol, "S1 post-upgrade stock_movements has location_id column");
Check(s1After.HasStockTransfersTable, "S1 post-upgrade stock_transfers table exists");
Check(s1After.TotalStockX1000 == s1Before.TotalStockX1000, "S1 post-upgrade total stock_on_hand unchanged");
Check(s1After.TotalValuationCentsX1000 == s1Before.TotalValuationCentsX1000, "S1 post-upgrade cost valuation unchanged");
Check(s1After.TotalSellingValuationCentsX1000 == s1Before.TotalSellingValuationCentsX1000, "S1 post-upgrade selling valuation unchanged");
Check(s1After.BucketRowCount == s1Before.BucketRowCount, "S1 post-upgrade bucket row count unchanged");
Check(s1After.BucketTotalX1000 == s1Before.BucketTotalX1000, "S1 post-upgrade bucket total unchanged");
Check(s1After.MovementCount == s1Before.MovementCount, "S1 post-upgrade movement count unchanged");
Check(s1After.MovementNetQtyX1000 == s1Before.MovementNetQtyX1000, "S1 post-upgrade movement net quantity unchanged");
Check(s1After.MovementsWithLocation == 0, "S1 post-upgrade historical movements retain NULL location_id");
Check(ProductBucketCount(s1.Factory, s1.ProdHistoricalNoBuckets) == 0, "S1 post-upgrade legacy product still has 0 buckets (no fabricated provenance)");

// Verify InventoryOnHand report preserves explicit unknown historical allocation
var snapshotTime = DateTimeOffset.UtcNow;
var reportService = new Salryn.Infrastructure.Reports.PreCrystalReportDatasetService(
    new Salryn.Infrastructure.Data.Services.SqliteOfficialReportingProjectionService(s1Comp.ConnectionFactory),
    clock: () => snapshotTime,
    inventoryConnectionFactory: s1Comp.ConnectionFactory);

var reportResult = await reportService.BuildDatasetAsync(
    new ProductionReportDatasetRequest(
        "inventory-on-hand",
        snapshotTime.AddDays(-1),
        snapshotTime,
        null,
        "LOCAL_SINGLE_STORE",
        null,
        s1.ActorId,
        null));
Check(reportResult.IsSuccess, "S1 InventoryOnHand dataset succeeds after upgrade");

var reportRows = reportResult.Value.Rows;
Check(reportRows.Count == 4, "S1 InventoryOnHand returns all 4 tracked products");

IReadOnlyDictionary<string, string> RowBySku(string sku) =>
    reportRows.Single(r => r.Values["sku"] == sku).Values;

var legacyRow = RowBySku("RC2-LEGACY");
Check(legacyRow["reconciliationStatus"] == "LEGACY_SHOP_POLICY", $"S1 legacy product is explicitly flagged LEGACY_SHOP_POLICY (actual: {legacyRow["reconciliationStatus"]})");
Check(legacyRow["recordedTotalQuantity"] == "10", $"S1 legacy product recordedTotalQuantity = 10 (actual: '{legacyRow["recordedTotalQuantity"]}')");

var allocRow = RowBySku("RC2-ALLOC");
Check(allocRow["reconciliationStatus"] == "RECONCILED", $"S1 allocated product is RECONCILED (actual: {allocRow["reconciliationStatus"]})");
Check(allocRow["shopQuantity"] == "25", $"S1 allocated product shopQuantity = 25 (actual: '{allocRow["shopQuantity"]}')");
Check(allocRow["warehouseQuantity"] == "0", $"S1 allocated product warehouseQuantity = 0 (actual: '{allocRow["warehouseQuantity"]}')");

var unrecRow = RowBySku("RC2-UNREC");
Check(unrecRow["reconciliationStatus"] != "RECONCILED", $"S1 unreconciled product remains explicitly unreconciled (actual: {unrecRow["reconciliationStatus"]})");
Check(string.IsNullOrEmpty(unrecRow["shopQuantity"]), $"S1 unreconciled product shopQuantity is explicitly unknown/blank (actual: '{unrecRow["shopQuantity"]}')");
Check(string.IsNullOrEmpty(unrecRow["warehouseQuantity"]), $"S1 unreconciled product warehouseQuantity is explicitly unknown/blank (actual: '{unrecRow["warehouseQuantity"]}')");

// ============================================================================
// SCENARIO 2: Repeat Initialization (Idempotency)
// ============================================================================
Console.WriteLine("=== SCENARIO 2: Repeat Initialization (Idempotency) ===");
var s1Init2 = s1Comp.DatabaseInitialization.InitializeDatabase();
var s1Init3 = s1Comp.DatabaseInitialization.InitializeDatabase();
Check(s1Init2.IsSuccess, "S2 second InitializeDatabase succeeds");
Check(s1Init3.IsSuccess, "S2 third InitializeDatabase succeeds");

var s1DetailedRepeat = CaptureDetailedSnapshot(s1.Factory);
var s1Repeat = s1DetailedRepeat.Aggregate;
Check(s1Repeat == s1After, "S2 repeat initialization produces identical DB snapshot");
AssertRowLevelPreservation("S2 repeat init", s1DetailedAfter, s1DetailedRepeat);
Check(s1Comp.DatabaseInitialization.CheckStatus().Value.PendingMigrationCount == 0, "S2 pending migration count is 0");

// ============================================================================
// SCENARIO 3: Pre-RC2 (v32) -> v33 -> v34 Full Upgrade
// ============================================================================
Console.WriteLine("=== SCENARIO 3: Pre-RC2 (v32) -> v33 -> v34 Upgrade ===");
var s3 = BuildPopulatedFixture("s3-v32-to-34", 32, fixtureRoots);
var s3DetailedBefore = CaptureDetailedSnapshot(s3.Factory);
var s3Before = s3DetailedBefore.Aggregate;
Check(s3Before.MaxVersion == 32, "S3 pre-upgrade max migration version is 32");
Check(s3Before.UnitCount == 8, "S3 pre-upgrade has 8 legacy units");

var s3Comp = SalrynLocalComposition.Create(s3.DbPaths);
var s3Init = s3Comp.DatabaseInitialization.InitializeDatabase();
Check(s3Init.IsSuccess, "S3 InitializeDatabase upgrades v32 through v33 and v34");

var s3DetailedAfter = CaptureDetailedSnapshot(s3.Factory);
var s3After = s3DetailedAfter.Aggregate;
Check(s3After.MaxVersion == 34, "S3 post-upgrade max migration version is 34");
Check(s3After.UnitCount == 34, "S3 v33 expands units from 8 to 34");
Check(s3After.WarehouseCount == 1, "S3 v34 creates WAREHOUSE");
Check(s3After.TotalStockX1000 == s3Before.TotalStockX1000, "S3 total stock unchanged");
Check(s3After.TotalValuationCentsX1000 == s3Before.TotalValuationCentsX1000, "S3 cost valuation unchanged");
Check(s3After.MovementsWithLocation == 0, "S3 historical movements retain NULL location_id");
Check(ProductBucketCount(s3.Factory, s3.ProdHistoricalNoBuckets) == 0, "S3 legacy product still has 0 buckets");
AssertRowLevelPreservation("S3 v32->v34", s3DetailedBefore, s3DetailedAfter);

// ============================================================================
// SCENARIO 4: Incompatible Existing Warehouse + Recovery
// ============================================================================
Console.WriteLine("=== SCENARIO 4: Incompatible Existing Warehouse & Recovery ===");
var s4 = BuildPopulatedFixture("s4-incompat-wh", 33, fixtureRoots);
using (var conn = s4.Factory.CreateConnection())
{
    conn.Open();
    using var cmd = conn.CreateCommand();
    cmd.CommandText = """
        INSERT INTO inventory_locations (id, code, name, location_type, is_active, created_at)
        VALUES ('00000000-0000-0000-0000-000000000999', 'warehouse', 'Incompatible Warehouse', 'Quarantine', 1, '2026-12-01T08:00:00Z');
        """;
    cmd.ExecuteNonQuery();
}
var s4DetailedBefore = CaptureDetailedSnapshot(s4.Factory);
var s4Before = s4DetailedBefore.Aggregate;
Check(s4Before.WarehouseCount == 1, "S4 pre-upgrade has incompatible lowercase 'warehouse' row");

var s4Comp = SalrynLocalComposition.Create(s4.DbPaths);
var s4Fail = s4Comp.DatabaseInitialization.InitializeDatabase();
Check(s4Fail.IsFailure, "S4 InitializeDatabase fails on incompatible existing warehouse");
Check(
    s4Fail.ErrorDetail.Message.Contains("Incompatible existing warehouse location", StringComparison.Ordinal),
    $"S4 failure message explains incompatible warehouse (actual: {s4Fail.ErrorDetail.Message})");

var s4DetailedAfterFail = CaptureDetailedSnapshot(s4.Factory);
var s4AfterFail = s4DetailedAfterFail.Aggregate;
Check(s4AfterFail == s4Before, "S4 failed v34 rolls back completely (schema, migrations, and data unchanged)");
AssertRowLevelPreservation("S4 rollback", s4DetailedBefore, s4DetailedAfterFail);

// Recovery: remediate incompatible warehouse location_type to SellableStorage
using (var conn = s4.Factory.CreateConnection())
{
    conn.Open();
    using var cmd = conn.CreateCommand();
    cmd.CommandText = """
        UPDATE inventory_locations
        SET location_type = 'SellableStorage'
        WHERE code = 'warehouse' COLLATE NOCASE;
        """;
    cmd.ExecuteNonQuery();
}

var s4Recover = s4Comp.DatabaseInitialization.InitializeDatabase();
Check(s4Recover.IsSuccess, "S4 recovery InitializeDatabase succeeds after remediation");

var s4DetailedAfterRecover = CaptureDetailedSnapshot(s4.Factory);
var s4AfterRecover = s4DetailedAfterRecover.Aggregate;
Check(s4AfterRecover.MaxVersion == 34, "S4 recovery records migration 34");
Check(s4AfterRecover.WarehouseCount == 1, "S4 recovery preserves existing compatible warehouse without duplicate");
Check(s4AfterRecover.HasMovementLocationCol, "S4 recovery adds stock_movements.location_id");
Check(s4AfterRecover.HasStockTransfersTable, "S4 recovery creates stock_transfers");
Check(s4AfterRecover.TotalStockX1000 == s4Before.TotalStockX1000, "S4 recovery preserves total stock");
Check(s4AfterRecover.TotalValuationCentsX1000 == s4Before.TotalValuationCentsX1000, "S4 recovery preserves valuation");
Check(s4AfterRecover.MovementsWithLocation == 0, "S4 recovery keeps historical movements NULL");
AssertRowLevelPreservation("S4 recovery", s4DetailedBefore, s4DetailedAfterRecover);

// ============================================================================
// SCENARIO 5: Interrupted Migration Rollback & Recovery
// ============================================================================
Console.WriteLine("=== SCENARIO 5: Interrupted Migration Rollback & Recovery ===");
var s5 = BuildPopulatedFixture("s5-interrupted", 33, fixtureRoots);
var s5DetailedBefore = CaptureDetailedSnapshot(s5.Factory);
var s5Before = s5DetailedBefore.Aggregate;

// Install trigger that aborts v34 AFTER ALTER TABLE stock_movements and CREATE TABLE stock_transfers
using (var conn = s5.Factory.CreateConnection())
{
    conn.Open();
    using var cmd = conn.CreateCommand();
    cmd.CommandText = """
        CREATE TRIGGER trg_qa_interrupt_v34
        BEFORE INSERT ON inventory_locations
        WHEN NEW.code = 'WAREHOUSE'
        BEGIN
            SELECT RAISE(ABORT, 'SIMULATED_INTERRUPTION_V34');
        END;
        """;
    cmd.ExecuteNonQuery();
}

var s5Comp = SalrynLocalComposition.Create(s5.DbPaths);
var s5Fail = s5Comp.DatabaseInitialization.InitializeDatabase();
Check(s5Fail.IsFailure, "S5 interrupted v34 fails");
Check(
    s5Fail.ErrorDetail.Message.Contains("SIMULATED_INTERRUPTION_V34", StringComparison.Ordinal),
    $"S5 failure surfaces interruption error (actual: {s5Fail.ErrorDetail.Message})");

var s5DetailedAfterFail = CaptureDetailedSnapshot(s5.Factory);
var s5AfterFail = s5DetailedAfterFail.Aggregate;
Check(s5AfterFail == s5Before, "S5 interrupted v34 rolls back DDL (ALTER TABLE, CREATE TABLE) and data completely");
AssertRowLevelPreservation("S5 rollback", s5DetailedBefore, s5DetailedAfterFail);

// Recovery: remove simulated interruption and re-run InitializeDatabase
using (var conn = s5.Factory.CreateConnection())
{
    conn.Open();
    using var cmd = conn.CreateCommand();
    cmd.CommandText = "DROP TRIGGER trg_qa_interrupt_v34;";
    cmd.ExecuteNonQuery();
}

var s5Recover = s5Comp.DatabaseInitialization.InitializeDatabase();
Check(s5Recover.IsSuccess, "S5 recovery InitializeDatabase succeeds after interruption cleared");

var s5DetailedAfterRecover = CaptureDetailedSnapshot(s5.Factory);
var s5AfterRecover = s5DetailedAfterRecover.Aggregate;
Check(s5AfterRecover.MaxVersion == 34, "S5 recovery records migration 34");
Check(s5AfterRecover.WarehouseCount == 1, "S5 recovery creates WAREHOUSE");
Check(s5AfterRecover.HasMovementLocationCol, "S5 recovery adds stock_movements.location_id");
Check(s5AfterRecover.HasStockTransfersTable, "S5 recovery creates stock_transfers");
Check(s5AfterRecover.TotalStockX1000 == s5Before.TotalStockX1000, "S5 recovery preserves total stock");
Check(s5AfterRecover.TotalValuationCentsX1000 == s5Before.TotalValuationCentsX1000, "S5 recovery preserves valuation");
Check(s5AfterRecover.MovementsWithLocation == 0, "S5 recovery keeps historical movements NULL");
Check(ProductBucketCount(s5.Factory, s5.ProdHistoricalNoBuckets) == 0, "S5 recovery preserves legacy 0-bucket provenance");
AssertRowLevelPreservation("S5 recovery", s5DetailedBefore, s5DetailedAfterRecover);

Console.WriteLine($"ALL {checks} RC2 UPGRADE QUALIFICATION CHECKS PASSED");
testsSucceeded = true;
}
finally
{
    SqliteConnection.ClearAllPools();
    var cleaned = new List<string>();
    var cleanupErrors = new List<string>();

    foreach (string dir in fixtureRoots)
    {
        try
        {
            if (Directory.Exists(dir))
                Directory.Delete(dir, recursive: true);

            if (!Directory.Exists(dir))
                cleaned.Add(dir);
            else
                cleanupErrors.Add($"{dir}: still exists after delete");
        }
        catch (Exception ex)
        {
            cleanupErrors.Add($"{dir}: {ex.Message}");
        }
    }

    if (cleaned.Count > 0)
        Console.WriteLine($"Disposable fixtures cleaned up ({cleaned.Count}): {string.Join(", ", cleaned)}");

    if (cleanupErrors.Count > 0)
    {
        Console.Error.WriteLine($"ERROR: Failed to clean up disposable fixtures: {string.Join("; ", cleanupErrors)}");
        if (testsSucceeded)
            Environment.ExitCode = 1;
    }
}

sealed record FixtureInfo(
    string Root,
    DbPaths DbPaths,
    SqliteConnectionFactory Factory,
    Guid ActorId,
    Guid ProdAllocated,
    Guid ProdQuarantine,
    Guid ProdHistoricalNoBuckets,
    Guid ProdUnreconciled);

sealed record ProductRowSnapshot(
    string Id,
    string? Sku,
    string? Barcode,
    string Name,
    string? Description,
    string? CategoryId,
    string? BrandId,
    string UnitId,
    string? UnitName,
    string? SupplierId,
    long? CostPriceCents,
    long SellingPriceCents,
    long? WholesalePriceCents,
    long StockOnHandX1000,
    long ReorderLevelX1000,
    int TrackStock,
    int AllowDiscount,
    int IsActive,
    string? Notes,
    int TaxClassification,
    string CreatedAt,
    string? UpdatedAt);

sealed record StockMovementRowSnapshot(
    string Id,
    string ProductId,
    int MovementType,
    long QtyChangeX1000,
    long? CostPriceCents,
    string? ReferenceType,
    string? ReferenceId,
    string? Reason,
    string UserId,
    string CreatedAt,
    string? LocationId);

sealed record StockBucketRowSnapshot(
    string Id,
    string ProductId,
    string LocationId,
    string? LocationCode,
    string BucketStatus,
    long QuantityX1000,
    string UpdatedAt);

sealed record DetailedDbSnapshot(
    DbSnapshot Aggregate,
    List<ProductRowSnapshot> Products,
    List<StockMovementRowSnapshot> Movements,
    List<StockBucketRowSnapshot> Buckets);

sealed record DbSnapshot(
    long MaxVersion,
    long MigrationCount,
    long UnitCount,
    long LocationCount,
    long WarehouseCount,
    long ProductCount,
    long TotalStockX1000,
    long TotalValuationCentsX1000,
    long TotalSellingValuationCentsX1000,
    long BucketRowCount,
    long BucketTotalX1000,
    long MovementCount,
    long MovementNetQtyX1000,
    bool HasMovementLocationCol,
    long MovementsWithLocation,
    bool HasStockTransfersTable);
