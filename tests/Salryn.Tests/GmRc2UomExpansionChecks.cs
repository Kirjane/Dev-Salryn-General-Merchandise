using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.Sqlite;
using Salryn.Api.Local.Auth;
using Salryn.Api.Local.Contracts;
using Salryn.Api.Local.Services;
using Salryn.Composition.Local;
using Salryn.Core.Common;
using Salryn.Core.Models;
using Salryn.Core.ReadModels;
using Salryn.Core.Security;
using Salryn.Core.Services;
using Salryn.Core.ValueObjects;
using Salryn.Infrastructure.Data;
using Salryn.Infrastructure.Data.Initialization;
using Salryn.Infrastructure.Data.Migrations;
using Salryn.Infrastructure.Data.Seeding;
using Salryn.Infrastructure.Data.Services;
using Salryn.Infrastructure.Paths;

namespace Salryn.Tests;

/// <summary>
/// Issue #9 (ANTIGRAVITY-SALRYN-GM-RC2-UOM-R1):
/// Verifies the 34-unit General Merchandise catalog, non-destructive Migration 33,
/// idempotence, duplicate-unit safety, populated 268-product RC1->RC2 upgrade with
/// data/settings/license/backup-restore retention, discrete vs. fractional quantity
/// validation, and focused operational regression across Product, Fast Add, Inventory,
/// POS Checkout, and Procure-to-Pay.
/// </summary>
public static class GmRc2UomExpansionChecks
{
    private static readonly (string Id, string Name, string Abbreviation, bool AllowsDecimal)[] OriginalEightUnits =
    {
        ("00000000-0000-0000-0000-000000000101", "Piece", "pc", false),
        ("00000000-0000-0000-0000-000000000102", "Pack", "pack", false),
        ("00000000-0000-0000-0000-000000000103", "Box", "box", false),
        ("00000000-0000-0000-0000-000000000104", "Kilogram", "kg", true),
        ("00000000-0000-0000-0000-000000000105", "Gram", "g", true),
        ("00000000-0000-0000-0000-000000000106", "Liter", "L", true),
        ("00000000-0000-0000-0000-000000000107", "Milliliter", "mL", true),
        ("00000000-0000-0000-0000-000000000108", "Meter", "m", true)
    };

    private static readonly (string Id, string Name, string Abbreviation, bool AllowsDecimal)[] AddedTwentySixUnits =
    {
        ("00000000-0000-0000-0000-000000000109", "Ream", "rm", false),
        ("00000000-0000-0000-0000-000000000110", "Sheet", "sht", false),
        ("00000000-0000-0000-0000-000000000111", "Pad", "pad", false),
        ("00000000-0000-0000-0000-000000000112", "Book", "bk", false),
        ("00000000-0000-0000-0000-000000000113", "Roll", "roll", false),
        ("00000000-0000-0000-0000-000000000114", "Bundle", "bdl", false),
        ("00000000-0000-0000-0000-000000000115", "Bag", "bag", false),
        ("00000000-0000-0000-0000-000000000116", "Sack", "sack", false),
        ("00000000-0000-0000-0000-000000000117", "Carton", "ctn", false),
        ("00000000-0000-0000-0000-000000000118", "Case", "cs", false),
        ("00000000-0000-0000-0000-000000000119", "Pouch", "pch", false),
        ("00000000-0000-0000-0000-000000000120", "Bottle", "btl", false),
        ("00000000-0000-0000-0000-000000000121", "Can", "can", false),
        ("00000000-0000-0000-0000-000000000122", "Jar", "jar", false),
        ("00000000-0000-0000-0000-000000000123", "Tube", "tube", false),
        ("00000000-0000-0000-0000-000000000124", "Set", "set", false),
        ("00000000-0000-0000-0000-000000000125", "Pair", "pr", false),
        ("00000000-0000-0000-0000-000000000126", "Dozen", "doz", false),
        ("00000000-0000-0000-0000-000000000127", "Spool", "spl", false),
        ("00000000-0000-0000-0000-000000000128", "Tray", "tray", false),
        ("00000000-0000-0000-0000-000000000129", "Milligram", "mg", true),
        ("00000000-0000-0000-0000-000000000130", "Millimeter", "mm", true),
        ("00000000-0000-0000-0000-000000000131", "Centimeter", "cm", true),
        ("00000000-0000-0000-0000-000000000132", "Inch", "in", true),
        ("00000000-0000-0000-0000-000000000133", "Foot", "ft", true),
        ("00000000-0000-0000-0000-000000000134", "Yard", "yd", true)
    };

    public static async Task RunAsync()
    {
        Console.WriteLine("[GM-RC2-UOM] Running 34-unit catalog, upgrade qualification, and regression checks...");

        VerifySeedDefinitionInvariants();

        string labRoot = Path.Combine(
            Path.GetTempPath(),
            "salryn-gm-rc2-uom-lab-" + Guid.NewGuid().ToString("N")[..10]);
        Directory.CreateDirectory(labRoot);

        try
        {
            await VerifyCleanDatabaseAndIdempotenceAsync(labRoot).ConfigureAwait(false);
            await VerifyPopulatedRc1ToRc2UpgradeWith268ProductsAsync(labRoot).ConfigureAwait(false);
            await VerifyDuplicateUnitConflictSafetyAsync(labRoot).ConfigureAwait(false);
            await VerifyOperationalConsumersAndQuantityValidationAsync(labRoot).ConfigureAwait(false);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            try
            {
                if (Directory.Exists(labRoot))
                {
                    Directory.Delete(labRoot, recursive: true);
                }
            }
            catch
            {
                // Best-effort temp cleanup on Windows file handles.
            }
        }

        Console.WriteLine("[GM-RC2-UOM] ALL CHECKS PASSED (34 units, v32->v33 268-product upgrade, backup/restore, quantity validation, operational regression).");
    }

    private static void VerifySeedDefinitionInvariants()
    {
        IReadOnlyList<SeedUnit> units = DefaultSeedData.Units;
        Require(units.Count == 34, $"Expected 34 units in DefaultSeedData.Units, found {units.Count}.");

        HashSet<string> ids = new(StringComparer.OrdinalIgnoreCase);
        HashSet<string> names = new(StringComparer.OrdinalIgnoreCase);
        HashSet<string> abbrevs = new(StringComparer.OrdinalIgnoreCase);

        foreach (SeedUnit u in units)
        {
            Require(Guid.TryParse(u.Id, out _), $"Unit ID must be valid GUID: {u.Id}");
            Require(ids.Add(u.Id), $"Duplicate unit ID: {u.Id}");
            Require(names.Add(u.Name), $"Duplicate unit name: {u.Name}");
            Require(!string.IsNullOrWhiteSpace(u.Abbreviation), $"Missing abbreviation for {u.Name}");
            Require(abbrevs.Add(u.Abbreviation!), $"Duplicate case-insensitive abbreviation: {u.Abbreviation}");
        }

        int discreteCount = units.Count(u => !u.AllowsDecimalQuantity);
        int measurementCount = units.Count(u => u.AllowsDecimalQuantity);
        Require(discreteCount == 23, $"Expected 23 discrete count units, found {discreteCount}.");
        Require(measurementCount == 11, $"Expected 11 measurement units, found {measurementCount}.");

        foreach (var expected in OriginalEightUnits.Concat(AddedTwentySixUnits))
        {
            SeedUnit? match = units.FirstOrDefault(u => u.Id == expected.Id);
            Require(match is not null, $"Missing expected unit {expected.Name} ({expected.Id}).");
            Require(match!.Name == expected.Name, $"Name mismatch for {expected.Id}: {match.Name} != {expected.Name}");
            Require(match.Abbreviation == expected.Abbreviation, $"Abbreviation mismatch for {expected.Name}: {match.Abbreviation} != {expected.Abbreviation}");
            Require(match.AllowsDecimalQuantity == expected.AllowsDecimal, $"AllowsDecimalQuantity mismatch for {expected.Name}");
        }

        Console.WriteLine("[GM-RC2-UOM] 1. Seed invariants PASS (34 units: 8 preserved + 26 added; 23 discrete, 11 measurement; unique IDs/names/abbreviations).");
    }

    private static async Task VerifyCleanDatabaseAndIdempotenceAsync(string labRoot)
    {
        DbPaths paths = CreateLabPaths(labRoot, "clean-v33");
        SalrynLocalComposition comp = SalrynLocalComposition.Create(paths);
        await comp.InitializeDatabaseAsync().ConfigureAwait(false);

        int maxVersion = QueryInt(paths.DatabasePath, "SELECT MAX(version) FROM schema_migrations;");
        Require(maxVersion == 33, $"Clean DB max migration version must be 33, found {maxVersion}.");

        IReadOnlyList<UnitReadModel> units = RequireSuccess(
            await comp.CatalogReadRepository.GetUnitsAsync(includeInactive: true).ConfigureAwait(false),
            "CleanDb.GetUnits");
        Require(units.Count == 34, $"Clean DB must contain 34 units, found {units.Count}.");

        // Repeat initialization / migration / seed idempotence
        await comp.InitializeDatabaseAsync().ConfigureAwait(false);
        new DatabaseSeeder(comp.ConnectionFactory).SeedDefaultData();

        IReadOnlyList<UnitReadModel> unitsAfterRepeat = RequireSuccess(
            await comp.CatalogReadRepository.GetUnitsAsync(includeInactive: true).ConfigureAwait(false),
            "CleanDb.GetUnitsAfterRepeat");
        Require(unitsAfterRepeat.Count == 34, $"After repeat migration/seed, expected 34 units, found {unitsAfterRepeat.Count}.");

        // Verify PRAGMA integrity_check
        string integrity = QueryString(paths.DatabasePath, "PRAGMA integrity_check;");
        Require(string.Equals(integrity, "ok", StringComparison.OrdinalIgnoreCase), $"Integrity check failed: {integrity}");

        Console.WriteLine("[GM-RC2-UOM] 2. Clean DB v33 + repeat migration/seed idempotence PASS.");
    }

    private static async Task VerifyPopulatedRc1ToRc2UpgradeWith268ProductsAsync(string labRoot)
    {
        DbPaths paths = CreateLabPaths(labRoot, "rc1-v32-upgrade-268");
        paths.EnsureDirectories();
        SqliteConnectionFactory factory = new(paths);

        // Step A: Build authentic v32 RC1 database (migrations 1..32 only + original 8 units)
        IDatabaseMigration[] v32Migrations = GetMigrationsThrough32();
        new MigrationRunner(factory, v32Migrations).RunPendingMigrations();

        using (SqliteConnection conn = factory.CreateConnection())
        {
            conn.Open();
            SqlitePragma.Apply(conn);
            using SqliteTransaction tx = conn.BeginTransaction();

            // Seed only the original 8 RC1 units
            foreach (var u in OriginalEightUnits)
            {
                Exec(conn, tx,
                    "INSERT INTO units (id, name, abbreviation, allows_decimal_quantity, is_active) VALUES ($id, $name, $abbr, $dec, 1);",
                    ("$id", u.Id), ("$name", u.Name), ("$abbr", u.Abbreviation), ("$dec", u.AllowsDecimal ? 1 : 0));
            }

            // Seed core roles, category, brand, user, store_settings, deployment_identity (license/install state)
            string now = "2026-12-01T12:00:00.0000000Z";
            string roleId = DefaultSeedData.AdminRoleId;
            string userId = "11111111-1111-1111-1111-111111111111";
            string catId = "00000000-0000-0000-0000-000000000202";
            string brandId = "00000000-0000-0000-0000-000000000301";

            Exec(conn, tx, "INSERT INTO roles (id, name, is_system_role, created_at) VALUES ($id, 'Admin', 1, $now);", ("$id", roleId), ("$now", now));
            Exec(conn, tx, "INSERT INTO users (id, username, display_name, password_hash, role_id, status, created_at) VALUES ($id, 'admin', 'GM Admin', 'hash-placeholder', $r, 1, $now);",
                ("$id", userId), ("$r", roleId), ("$now", now));
            Exec(conn, tx, "INSERT INTO categories (id, name, is_active) VALUES ($id, 'General Merchandise', 1);", ("$id", catId));
            Exec(conn, tx, "INSERT INTO brands (id, name, is_active) VALUES ($id, 'Generic', 1);", ("$id", brandId));
            Exec(conn, tx, "INSERT INTO store_settings (id, store_name, currency_label, receipt_width_mm, tax_mode_enabled, shift_mode_enabled, allow_negative_stock, created_at, updated_at) VALUES ('00000000-0000-0000-0000-000000000501', 'Salryn GM QA Store', 'PHP', 80, 0, 1, 0, $now, $now);", ("$now", now));
            Exec(conn, tx, "INSERT INTO app_metadata (key, value, updated_at) VALUES ('license_state_sentinel', 'ACTIVE_OFFLINE_QA_V1', $now);", ("$now", now));

            // Populate 268 RC1 products across all 8 original units (matching the 268-product operational baseline)
            for (int i = 1; i <= 268; i++)
            {
                string pid = $"22222222-2222-2222-2222-{i:D12}";
                var u = OriginalEightUnits[(i - 1) % OriginalEightUnits.Length];
                long priceCents = 1500L + (i * 25L);
                long stockX1000 = u.AllowsDecimal ? (i * 250L) : (i * 1000L);
                string productName = i == 268 ? "Bond Paper Ñoño 268" : $"GM Catalog Product {i:D3}";
                string barcode = $"4800000{i:D6}";

                Exec(conn, tx, """
                    INSERT INTO products (id, sku, barcode, name, category_id, brand_id, unit_id, cost_price_cents, selling_price_cents, stock_on_hand_x1000, reorder_level_x1000, track_stock, allow_discount, is_active, created_at)
                    VALUES ($id, $sku, $bc, $name, $cat, $brand, $unit, $cost, $price, $stock, 5000, 1, 1, 1, $now);
                    """,
                    ("$id", pid), ("$sku", $"GM-{i:D4}"), ("$bc", barcode), ("$name", productName),
                    ("$cat", catId), ("$brand", brandId), ("$unit", u.Id),
                    ("$cost", priceCents - 500L), ("$price", priceCents), ("$stock", stockX1000), ("$now", now));
            }

            // Add historical sale + sale_item + audit_log to verify full history retention
            string saleId = "33333333-3333-3333-3333-333333333333";
            Exec(conn, tx, """
                INSERT INTO sales (id, receipt_no, sale_date, cashier_user_id, subtotal_cents, discount_cents, tax_cents, total_cents, amount_paid_cents, change_cents, status, created_at)
                VALUES ($id, 'SLRN-2026-000001', $now, $uid, 3050, 0, 0, 3050, 5000, 1950, 1, $now);
                """, ("$id", saleId), ("$now", now), ("$uid", userId));
            Exec(conn, tx, """
                INSERT INTO sale_items (id, sale_id, product_id, product_name_snapshot, barcode_snapshot, unit_name_snapshot, qty_x1000, unit_price_cents, discount_cents, line_total_cents)
                VALUES ('44444444-4444-4444-4444-444444444444', $sid, '22222222-2222-2222-2222-000000000001', 'GM Catalog Product 001', '4800000000001', 'Piece', 2000, 1525, 0, 3050);
                """, ("$sid", saleId));
            Exec(conn, tx, """
                INSERT INTO audit_logs (id, user_id, action, entity_type, entity_id, reason, created_at)
                VALUES ('55555555-5555-5555-5555-555555555555', $uid, 'RC1_BASELINE_IMPORT', 'Product', '22222222-2222-2222-2222-000000000268', '268 products verified', $now);
                """, ("$uid", userId), ("$now", now));

            tx.Commit();
        }

        // Capture pre-upgrade cryptographic fingerprint of all 268 products
        string preUpgradeProductsHash = HashProductsSnapshot(paths.DatabasePath);
        Require(QueryInt(paths.DatabasePath, "SELECT COUNT(*) FROM units;") == 8, "Pre-upgrade RC1 DB must have 8 units.");
        Require(QueryInt(paths.DatabasePath, "SELECT MAX(version) FROM schema_migrations;") == 32, "Pre-upgrade RC1 DB must be at v32.");

        // Step B: Upgrade populated v32 RC1 DB -> v33 RC2 via authoritative orchestrator
        SalrynLocalComposition upgraded = SalrynLocalComposition.Create(paths);
        await upgraded.InitializeDatabaseAsync().ConfigureAwait(false);

        Require(QueryInt(paths.DatabasePath, "SELECT MAX(version) FROM schema_migrations;") == 33, "Upgraded DB must be at v33.");
        Require(QueryInt(paths.DatabasePath, "SELECT COUNT(*) FROM units;") == 34, "Upgraded DB must have 34 units.");
        Require(QueryInt(paths.DatabasePath, "SELECT COUNT(*) FROM products;") == 268, "All 268 products must be preserved.");

        string postUpgradeProductsHash = HashProductsSnapshot(paths.DatabasePath);
        Require(preUpgradeProductsHash == postUpgradeProductsHash,
            "268-product snapshot hash changed during RC1->RC2 upgrade!");

        // Verify historical sales, audit, users, settings, and license/deployment metadata preserved
        Require(QueryInt(paths.DatabasePath, "SELECT COUNT(*) FROM sales WHERE id = '33333333-3333-3333-3333-333333333333' AND total_cents = 3050;") == 1, "Historical sale lost.");
        Require(QueryInt(paths.DatabasePath, "SELECT COUNT(*) FROM sale_items WHERE id = '44444444-4444-4444-4444-444444444444' AND unit_name_snapshot = 'Piece';") == 1, "Historical sale item lost.");
        Require(QueryInt(paths.DatabasePath, "SELECT COUNT(*) FROM audit_logs WHERE id = '55555555-5555-5555-5555-555555555555';") == 1, "Audit log lost.");
        Require(QueryString(paths.DatabasePath, "SELECT store_name FROM store_settings LIMIT 1;") == "Salryn GM QA Store", "Store settings altered.");
        Require(QueryString(paths.DatabasePath, "SELECT value FROM app_metadata WHERE key = 'license_state_sentinel';") == "ACTIVE_OFFLINE_QA_V1", "License metadata altered.");
        Require(QueryString(paths.DatabasePath, "SELECT id FROM deployment_identity LIMIT 1;") == DeploymentIdentitySchemaMigration.DeploymentIdentityRowId, "Deployment identity altered.");
        Require(QueryString(paths.DatabasePath, "PRAGMA foreign_key_check;") == string.Empty, "Foreign key check failed after upgrade.");
        Require(QueryString(paths.DatabasePath, "PRAGMA integrity_check;") == "ok", "Integrity check failed after upgrade.");

        // Step C: Verify Backup & Restore compatibility on upgraded v33 database
        SqliteBackupRecoveryService recovery = new(paths);
        Result<string> backupResult = recovery.CreateBackup();
        Require(backupResult.IsSuccess, $"v33 backup creation failed: {backupResult.Error}");

        Result<BackupVerificationSummary> verifyResult = recovery.VerifyBackup(backupResult.Value);
        Require(verifyResult.IsSuccess, $"v33 backup verification failed: {verifyResult.Error}");
        Require(verifyResult.Value.BackupMigrationVersion == 33, $"Backup migration version must be 33, got {verifyResult.Value.BackupMigrationVersion}.");
        Require(verifyResult.Value.SupportedMigrationVersion == 33, $"Supported migration version must be 33, got {verifyResult.Value.SupportedMigrationVersion}.");
        Require(verifyResult.Value.IsRestorable && verifyResult.Value.MigrationVersionCompatible && verifyResult.Value.CriticalTablesExist,
            "v33 backup must be restorable and migration-compatible.");

        // Verify restore round-trip preserves 34 units and all 268 products
        Result<BackupRestoreResult> restoreResult = recovery.RestoreVerifiedBackup(verifyResult.Value, SqliteBackupRecoveryService.RestoreConfirmationText);
        Require(restoreResult.IsSuccess, $"v33 backup restore failed: {restoreResult.Error}");
        Require(QueryInt(paths.DatabasePath, "SELECT COUNT(*) FROM units;") == 34, "Restored v33 DB must have 34 units.");
        Require(HashProductsSnapshot(paths.DatabasePath) == preUpgradeProductsHash, "Restored v33 DB must preserve all 268 products identically.");

        Console.WriteLine($"[GM-RC2-UOM] 3. Populated RC1 (v32) -> RC2 (v33) upgrade PASS (268/268 products hash={postUpgradeProductsHash[..12]}..., history/settings/license retained, v33 backup+restore verified).");
    }

    private static async Task VerifyDuplicateUnitConflictSafetyAsync(string labRoot)
    {
        DbPaths paths = CreateLabPaths(labRoot, "duplicate-unit-conflict");
        paths.EnsureDirectories();
        SqliteConnectionFactory factory = new(paths);

        // Migrate through v32 and pre-insert a custom "Ream" row with a different ID before v33 runs
        new MigrationRunner(factory, GetMigrationsThrough32()).RunPendingMigrations();
        string customReamId = "99999999-9999-9999-9999-999999999109";
        using (SqliteConnection conn = factory.CreateConnection())
        {
            conn.Open();
            SqlitePragma.Apply(conn);
            using SqliteTransaction tx = conn.BeginTransaction();
            Exec(conn, tx,
                "INSERT INTO units (id, name, abbreviation, allows_decimal_quantity, is_active) VALUES ($id, 'Ream', 'ream-custom', 0, 1);",
                ("$id", customReamId));
            tx.Commit();
        }

        // Upgrade to v33 must NOT throw on UNIQUE(name) conflict and must preserve the pre-existing custom row
        SalrynLocalComposition comp = SalrynLocalComposition.Create(paths);
        await comp.InitializeDatabaseAsync().ConfigureAwait(false);

        Require(QueryInt(paths.DatabasePath, "SELECT MAX(version) FROM schema_migrations;") == 33, "Migration 33 must succeed despite pre-existing unit name.");
        Require(QueryString(paths.DatabasePath, "SELECT id FROM units WHERE name = 'Ream';") == customReamId, "Pre-existing Ream unit ID must be preserved untouched.");
        Require(QueryInt(paths.DatabasePath, "SELECT COUNT(*) FROM units;") == 34, "Total units should be 34 (1 pre-existing Ream + 33 inserted).");

        Console.WriteLine("[GM-RC2-UOM] 4. Duplicate unit name conflict safety PASS (non-destructive INSERT OR IGNORE preserved pre-existing row).");
    }

    private static async Task VerifyOperationalConsumersAndQuantityValidationAsync(string labRoot)
    {
        DbPaths paths = CreateLabPaths(labRoot, "ops-regression");
        SalrynLocalComposition comp = SalrynLocalComposition.Create(paths);
        await comp.InitializeDatabaseAsync().ConfigureAwait(false);

        // Bootstrap admin user
        Guid adminUserId = Guid.NewGuid();
        using (SqliteConnection conn = comp.ConnectionFactory.CreateConnection())
        {
            conn.Open();
            SqlitePragma.Apply(conn);
            using SqliteTransaction tx = conn.BeginTransaction();
            string now = DateTimeOffset.UtcNow.ToString("O");
            Exec(conn, tx, "INSERT INTO users (id, username, display_name, password_hash, role_id, status, created_at) VALUES ($id, 'opsadmin', 'Ops Admin', 'hash', $r, 1, $now);",
                ("$id", adminUserId.ToString("D")), ("$r", DefaultSeedData.AdminRoleId), ("$now", now));
            Exec(conn, tx, "INSERT INTO store_settings (id, store_name, currency_label, receipt_width_mm, tax_mode_enabled, shift_mode_enabled, allow_negative_stock, created_at, updated_at) VALUES ('00000000-0000-0000-0000-000000000501', 'Salryn GM Ops Test', 'PHP', 80, 0, 1, 0, $now, $now);", ("$now", now));
            tx.Commit();
        }

        LocalApiSession session = new(
            SessionId: "sess-rc2-uom",
            UserId: adminUserId,
            Username: "opsadmin",
            DisplayName: "Ops Admin",
            RoleName: "Admin",
            RoleId: Guid.Parse(DefaultSeedData.AdminRoleId),
            Status: UserStatus.Active,
            Permissions: DefaultSeedData.AdminPermissions,
            StartedAt: DateTimeOffset.UtcNow);

        Guid reamId = Guid.Parse("00000000-0000-0000-0000-000000000109");   // discrete
        Guid rollId = Guid.Parse("00000000-0000-0000-0000-000000000113");   // discrete
        Guid bottleId = Guid.Parse("00000000-0000-0000-0000-000000000120"); // discrete
        Guid yardId = Guid.Parse("00000000-0000-0000-0000-000000000134");   // measurement (decimal)
        Guid cmId = Guid.Parse("00000000-0000-0000-0000-000000000131");     // measurement (decimal)

        // 5A. Product Create/Update + ReorderLevel discrete/fractional validation
        ProductManagementApiService productSvc = new(comp);

        Result<ProductManagementWriteResponse> badReamReorder = await productSvc.CreateAsync(new ProductManagementWriteRequest(
            ProductName: "A4 Bond Paper Ream",
            Barcode: "4809990000001",
            UnitId: reamId,
            CategoryId: null,
            BrandId: null,
            SellingPrice: 225.00m,
            CostPrice: 180.00m,
            ReorderLevel: 1.5m)).ConfigureAwait(false);
        Require(badReamReorder.IsFailure && badReamReorder.ErrorDetail.Code == "Products.FractionalQuantityNotAllowed",
            $"Expected fractional reorder rejection for Ream, got: {badReamReorder.ErrorDetail.Code}");

        ProductManagementWriteResponse reamProd = RequireSuccess(
            await productSvc.CreateAsync(new ProductManagementWriteRequest(
                ProductName: "A4 Bond Paper Ream",
                Barcode: "4809990000001",
                UnitId: reamId,
                CategoryId: null,
                BrandId: null,
                SellingPrice: 225.00m,
                CostPrice: 180.00m,
                ReorderLevel: 5m)).ConfigureAwait(false),
            "CreateReamProduct");
        Require(reamProd.Product.UnitName == "Ream" && !reamProd.Product.UnitAllowsDecimalQuantity, "Ream product unit metadata mismatch.");

        ProductManagementWriteResponse yardProd = RequireSuccess(
            await productSvc.CreateAsync(new ProductManagementWriteRequest(
                ProductName: "Plastic Cover Clear",
                Barcode: "4809990000002",
                UnitId: yardId,
                CategoryId: null,
                BrandId: null,
                SellingPrice: 40.00m,
                CostPrice: 25.00m,
                ReorderLevel: 2.5m)).ConfigureAwait(false),
            "CreateYardProduct");
        Require(yardProd.Product.UnitName == "Yard" && yardProd.Product.UnitAllowsDecimalQuantity, "Yard product unit metadata mismatch.");

        // 5B. Fast Add with Bottle (discrete) and Centimeter (decimal)
        FastAddProductApiService fastAddSvc = new(comp);

        Result<FastAddProductResponse> badBottleFastAdd = await fastAddSvc.FastAddAsync(new FastAddProductRequest(
            ProductName: "Glue White Bottle",
            Barcode: "4809990000003",
            UnitId: bottleId,
            SellingPrice: 35.00m,
            InitialStockQuantity: 2.5m), session).ConfigureAwait(false);
        Require(badBottleFastAdd.IsFailure && badBottleFastAdd.ErrorDetail.Code == "FastAdd.FractionalQuantityNotAllowed",
            $"Expected fractional initial stock rejection for Bottle, got: {badBottleFastAdd.ErrorDetail.Code}");

        FastAddProductResponse bottleFastAdd = RequireSuccess(
            await fastAddSvc.FastAddAsync(new FastAddProductRequest(
                ProductName: "Glue White Bottle",
                Barcode: "4809990000003",
                UnitId: bottleId,
                SellingPrice: 35.00m,
                InitialStockQuantity: 12m), session).ConfigureAwait(false),
            "FastAddBottle");
        Require(bottleFastAdd.Product.UnitName == "Bottle" && bottleFastAdd.Product.StockOnHand == 12m, "FastAdd Bottle mismatch.");

        FastAddProductResponse cmFastAdd = RequireSuccess(
            await fastAddSvc.FastAddAsync(new FastAddProductRequest(
                ProductName: "Ribbon Satin",
                Barcode: "4809990000004",
                UnitId: cmId,
                SellingPrice: 2.00m,
                InitialStockQuantity: 150.5m), session).ConfigureAwait(false),
            "FastAddCentimeter");
        Require(cmFastAdd.Product.UnitName == "Centimeter" && cmFastAdd.Product.StockOnHand == 150.5m && cmFastAdd.Product.UnitAllowsDecimalQuantity,
            "FastAdd Centimeter mismatch.");

        // 5C. Inventory Stock-In & Adjustment validation
        InventoryManagementApiService invSvc = new(comp);

        Result<StockWriteResponse> badReamStockIn = await invSvc.StockInAsync(
            new StockInRequest(reamProd.Product.Id, 1.25m, "Delivery", "DR-001"), session).ConfigureAwait(false);
        Require(badReamStockIn.IsFailure && badReamStockIn.ErrorDetail.Code == "Inventory.FractionalQuantityNotAllowed",
            $"Expected fractional stock-in rejection for Ream, got: {badReamStockIn.ErrorDetail.Code}");

        StockWriteResponse reamStockIn = RequireSuccess(
            await invSvc.StockInAsync(new StockInRequest(reamProd.Product.Id, 10m, "Initial delivery", "DR-001"), session).ConfigureAwait(false),
            "StockInReam");
        Require(reamStockIn.Product.StockOnHand == 10m, "Ream stock should be 10.");

        StockWriteResponse yardStockIn = RequireSuccess(
            await invSvc.StockInAsync(new StockInRequest(yardProd.Product.Id, 10.5m, "Roll cut delivery", "DR-002"), session).ConfigureAwait(false),
            "StockInYard");
        Require(yardStockIn.Product.StockOnHand == 10.5m, "Yard stock should be 10.5.");

        StockWriteResponse yardAdjust = RequireSuccess(
            await invSvc.AdjustAsync(new StockAdjustmentRequest(yardProd.Product.Id, "remove", 0.25m, "Damaged edge", "ADJ-001"), session).ConfigureAwait(false),
            "AdjustYard");
        Require(yardAdjust.Product.StockOnHand == 10.25m, "Yard stock after 0.25 remove should be 10.25.");

        // 5D. Host POS Checkout: reject fractional Ream, succeed whole Ream + fractional Yard, verify financial integrity & receipt snapshot
        HostOperatorApiServices hostOps = HostOperatorApiServices.Create(comp);
        RequireSuccess(
            await hostOps.CashierSessionService.OpenAsync(
                new OpenCashierSessionRequest(adminUserId, Money.FromCents(100000), "RC2 UOM test shift")).ConfigureAwait(false),
            "OpenShift");

        HostOperatorCheckoutOperationResult badCheckout = await hostOps.CheckoutService.SubmitAsync(
            adminUserId,
            "Ops Admin",
            new HostOperatorCheckoutRequest(
                Lines: new[] { new HostOperatorCheckoutLineRequest(reamProd.Product.Id, 1500L) },
                Payments: new[] { new HostOperatorCheckoutPaymentRequest("Cash", 33750L) },
                ClientRequestId: Guid.NewGuid().ToString("D")),
            CancellationToken.None).ConfigureAwait(false);
        Require(!badCheckout.Ok && badCheckout.Code == "HostOperator.Checkout.FractionalQuantityNotAllowed",
            $"Expected fractional checkout rejection for Ream, got: {badCheckout.Code}");

        // Valid mixed sale: 2 Ream @ PHP 225.00 = PHP 450.00 + 1.25 Yard @ PHP 40.00 = PHP 50.00 => Total PHP 500.00 (50000 cents)
        HostOperatorCheckoutOperationResult validCheckout = await hostOps.CheckoutService.SubmitAsync(
            adminUserId,
            "Ops Admin",
            new HostOperatorCheckoutRequest(
                Lines: new[]
                {
                    new HostOperatorCheckoutLineRequest(reamProd.Product.Id, 2000L),
                    new HostOperatorCheckoutLineRequest(yardProd.Product.Id, 1250L)
                },
                Payments: new[] { new HostOperatorCheckoutPaymentRequest("Cash", 50000L) },
                ClientRequestId: Guid.NewGuid().ToString("D")),
            CancellationToken.None).ConfigureAwait(false);
        Require(validCheckout.Ok && validCheckout.Checkout is not null && !string.IsNullOrWhiteSpace(validCheckout.Checkout.SaleId),
            $"Valid mixed discrete+fractional checkout failed: {validCheckout.Code} - {validCheckout.Message}");
        Require(validCheckout.Checkout!.TotalCents == 50000L, $"Expected exact total 50000 cents (PHP 500.00), got {validCheckout.Checkout.TotalCents}.");

        // Verify stock deduction and persisted unit_name_snapshot on sale_items
        ProductDetailReadModel? reamAfter = RequireSuccess(
            await comp.ProductReadRepository.FindDetailByIdAsync(reamProd.Product.Id).ConfigureAwait(false),
            "ReamAfterSale");
        ProductDetailReadModel? yardAfter = RequireSuccess(
            await comp.ProductReadRepository.FindDetailByIdAsync(yardProd.Product.Id).ConfigureAwait(false),
            "YardAfterSale");
        Require(reamAfter!.StockOnHand.ValueX1000 == 8000L, $"Ream stock after selling 2 should be 8000x1000, got {reamAfter.StockOnHand.ValueX1000}.");
        Require(yardAfter!.StockOnHand.ValueX1000 == 9000L, $"Yard stock after selling 1.25 from 10.25 should be 9000x1000, got {yardAfter.StockOnHand.ValueX1000}.");

        int reamSnapshotCount = QueryInt(paths.DatabasePath, "SELECT COUNT(*) FROM sale_items WHERE unit_name_snapshot = 'Ream' AND qty_x1000 = 2000 AND line_total_cents = 45000;");
        int yardSnapshotCount = QueryInt(paths.DatabasePath, "SELECT COUNT(*) FROM sale_items WHERE unit_name_snapshot = 'Yard' AND qty_x1000 = 1250 AND line_total_cents = 5000;");
        Require(reamSnapshotCount == 1 && yardSnapshotCount == 1, "Sale item unit_name_snapshot or line_total_cents mismatch.");

        // 5E. Procure-to-Pay foundation catalog exposes all 34 units
        SqliteProcureToPayService lpiSvc = new(comp.ConnectionFactory);
        var foundation = RequireSuccess(await lpiSvc.GetFoundationCatalogAsync().ConfigureAwait(false), "LpiFoundation");
        Require(foundation.UnitsOfMeasure.Count == 34, $"LPI foundation must expose 34 units, found {foundation.UnitsOfMeasure.Count}.");
        Require(foundation.UnitsOfMeasure.Any(u => u.Id == rollId && u.Code == "roll" && !u.AllowsDecimalQuantity), "LPI foundation missing Roll discrete unit.");
        Require(foundation.UnitsOfMeasure.Any(u => u.Id == yardId && u.Code == "yd" && u.AllowsDecimalQuantity), "LPI foundation missing Yard measurement unit.");

        // 5F. OperatorReadService /api/products/catalog/units returns all 34 units with abbreviation + allowsDecimalQuantity
        OperatorReadService readSvc = new(comp);
        IReadOnlyList<CatalogOptionResponse> apiUnits = RequireSuccess(
            await readSvc.GetProductUnitsAsync().ConfigureAwait(false),
            "ApiCatalogUnits");
        Require(apiUnits.Count == 34, $"API catalog units must return 34 units, found {apiUnits.Count}.");
        CatalogOptionResponse? apiReam = apiUnits.FirstOrDefault(u => u.Id == reamId);
        CatalogOptionResponse? apiYard = apiUnits.FirstOrDefault(u => u.Id == yardId);
        Require(apiReam is not null && apiReam.Abbreviation == "rm" && !apiReam.AllowsDecimalQuantity, "API Ream option metadata mismatch.");
        Require(apiYard is not null && apiYard.Abbreviation == "yd" && apiYard.AllowsDecimalQuantity, "API Yard option metadata mismatch.");

        Console.WriteLine("[GM-RC2-UOM] 5. Operational consumers & quantity validation PASS (Products, Fast Add, Inventory, Host POS Checkout, Receipt snapshots, LPI Foundation, API Catalog).");
    }

    private static IDatabaseMigration[] GetMigrationsThrough32() =>
        new IDatabaseMigration[]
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
            new SupplierPaymentActualDisbursementDateMigration()
        };

    private static DbPaths CreateLabPaths(string root, string name)
    {
        string dir = Path.Combine(root, name);
        Directory.CreateDirectory(dir);
        DbPaths paths = DbPaths.CreateDevelopment(dir);
        paths.EnsureDirectories();
        return paths;
    }

    private static string HashProductsSnapshot(string dbPath)
    {
        StringBuilder sb = new();
        using SqliteConnection conn = new($"Data Source={dbPath};Mode=ReadOnly;");
        conn.Open();
        using SqliteCommand cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT id, sku, barcode, name, unit_id, cost_price_cents, selling_price_cents, stock_on_hand_x1000, reorder_level_x1000, is_active
            FROM products
            ORDER BY id;
            """;
        using SqliteDataReader reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            sb.Append(reader.GetString(0)).Append('|')
              .Append(reader.IsDBNull(1) ? "" : reader.GetString(1)).Append('|')
              .Append(reader.IsDBNull(2) ? "" : reader.GetString(2)).Append('|')
              .Append(reader.GetString(3)).Append('|')
              .Append(reader.GetString(4)).Append('|')
              .Append(reader.IsDBNull(5) ? "" : reader.GetInt64(5).ToString()).Append('|')
              .Append(reader.GetInt64(6)).Append('|')
              .Append(reader.GetInt64(7)).Append('|')
              .Append(reader.GetInt64(8)).Append('|')
              .Append(reader.GetInt32(9)).Append('\n');
        }

        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString()));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static int QueryInt(string dbPath, string sql)
    {
        using SqliteConnection conn = new($"Data Source={dbPath};Mode=ReadOnly;");
        conn.Open();
        using SqliteCommand cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        return Convert.ToInt32(cmd.ExecuteScalar() ?? 0);
    }

    private static string QueryString(string dbPath, string sql)
    {
        using SqliteConnection conn = new($"Data Source={dbPath};Mode=ReadOnly;");
        conn.Open();
        using SqliteCommand cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        object? val = cmd.ExecuteScalar();
        return val is null || val is DBNull ? string.Empty : Convert.ToString(val) ?? string.Empty;
    }

    private static void Exec(SqliteConnection conn, SqliteTransaction tx, string sql, params (string Key, object? Value)[] parameters)
    {
        using SqliteCommand cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = sql;
        foreach (var (k, v) in parameters)
        {
            cmd.Parameters.AddWithValue(k, v ?? DBNull.Value);
        }

        cmd.ExecuteNonQuery();
    }

    private static T RequireSuccess<T>(Result<T> result, string step)
    {
        if (result.IsFailure)
        {
            throw new InvalidOperationException($"{step} failed: {result.ErrorDetail.Code} - {result.ErrorDetail.Message}");
        }

        return result.Value;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException("GM-RC2-UOM assertion failed: " + message);
        }
    }
}
