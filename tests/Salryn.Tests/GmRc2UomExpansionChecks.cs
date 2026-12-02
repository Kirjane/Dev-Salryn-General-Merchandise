using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.Sqlite;
using Salryn.Api.Local.Auth;
using Salryn.Api.Local.Contracts;
using Salryn.Api.Local.Services;
using Salryn.Composition.Local;
using Salryn.Core.Common;
using Salryn.Core.Models;
using Salryn.Core.Models.ProcureToPay;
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
            await VerifyDuplicateAndIncompatibleMigrationCollisionsAsync(labRoot).ConfigureAwait(false);
            await VerifyOperationalConsumersAndQuantityValidationAsync(labRoot).ConfigureAwait(false);
            await VerifyR01ProcurementAndLpiEnforcementAsync(labRoot).ConfigureAwait(false);
            await VerifyR02CustomerOrdersAndQuotationsAsync(labRoot).ConfigureAwait(false);
            await VerifyR03ProductUnitEditFenceAndSharedCheckoutBoundaryAsync(labRoot).ConfigureAwait(false);
            await VerifyR04LegacyFractionalCountCompatibilityAsync(labRoot).ConfigureAwait(false);
            await VerifyR05SubUnitAndMultiLineHalfCentDigitalCheckoutAsync(labRoot).ConfigureAwait(false);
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

    private static async Task VerifyDuplicateAndIncompatibleMigrationCollisionsAsync(string labRoot)
    {
        // R06-A: Compatible existing custom-ID Ream row (discrete, active, non-colliding abbreviation) is preserved untouched.
        DbPaths compatiblePaths = CreateLabPaths(labRoot, "r06-compatible-ream");
        compatiblePaths.EnsureDirectories();
        SqliteConnectionFactory compatibleFactory = new(compatiblePaths);
        new MigrationRunner(compatibleFactory, GetMigrationsThrough32()).RunPendingMigrations();
        string customReamId = "99999999-9999-9999-9999-999999999109";
        using (SqliteConnection conn = compatibleFactory.CreateConnection())
        {
            conn.Open();
            SqlitePragma.Apply(conn);
            using SqliteTransaction tx = conn.BeginTransaction();
            Exec(conn, tx,
                "INSERT INTO units (id, name, abbreviation, allows_decimal_quantity, is_active) VALUES ($id, 'Ream', 'ream-custom', 0, 1);",
                ("$id", customReamId));
            tx.Commit();
        }

        SalrynLocalComposition comp = SalrynLocalComposition.Create(compatiblePaths);
        await comp.InitializeDatabaseAsync().ConfigureAwait(false);
        Require(QueryInt(compatiblePaths.DatabasePath, "SELECT MAX(version) FROM schema_migrations;") == 33, "Compatible custom Ream must upgrade to v33.");
        Require(QueryString(compatiblePaths.DatabasePath, "SELECT id FROM units WHERE name = 'Ream';") == customReamId, "Compatible custom Ream ID must be preserved.");
        Require(QueryInt(compatiblePaths.DatabasePath, "SELECT COUNT(*) FROM units;") == 34, "Compatible upgrade must yield 34 units.");

        // R06-R2: Compatible custom-ID case/whitespace variants ('ream', '  Ream  ') with abbreviation 'rm'
        // must survive FULL v32->v33 InitializeDatabaseAsync + repeat seeding without duplicate 'Ream' creation.
        foreach (var (variantCase, variantName) in new[] { ("r06-r2-lowercase-ream", "ream"), ("r06-r2-whitespace-ream", "  Ream  ") })
        {
            DbPaths variantPaths = CreateLabPaths(labRoot, variantCase);
            variantPaths.EnsureDirectories();
            SqliteConnectionFactory variantFactory = new(variantPaths);
            new MigrationRunner(variantFactory, GetMigrationsThrough32()).RunPendingMigrations();
            string customAliasId = "99999999-9999-9999-9999-999999999119";
            string prodId = "88888888-8888-8888-8888-888888888119";
            string now = "2026-12-01T10:00:00.0000000Z";
            using (SqliteConnection conn = variantFactory.CreateConnection())
            {
                conn.Open();
                SqlitePragma.Apply(conn);
                using SqliteTransaction tx = conn.BeginTransaction();
                foreach (var u in OriginalEightUnits)
                {
                    Exec(conn, tx, "INSERT INTO units (id, name, abbreviation, allows_decimal_quantity, is_active) VALUES ($id, $n, $a, $d, 1);",
                        ("$id", u.Id), ("$n", u.Name), ("$a", u.Abbreviation), ("$d", u.AllowsDecimal ? 1 : 0));
                }
                Exec(conn, tx,
                    "INSERT INTO units (id, name, abbreviation, allows_decimal_quantity, is_active) VALUES ($id, $name, 'rm', 0, 1);",
                    ("$id", customAliasId), ("$name", variantName));
                Exec(conn, tx, """
                    INSERT INTO products (id, sku, barcode, name, unit_id, selling_price_cents, stock_on_hand_x1000, reorder_level_x1000, track_stock, allow_discount, is_active, created_at)
                    VALUES ($pid, 'ALIAS-RM', '4806660000001', 'Alias Ream Paper', $uid, 20000, 3000, 1000, 1, 1, 1, $now);
                    """, ("$pid", prodId), ("$uid", customAliasId), ("$now", now));
                tx.Commit();
            }

            SalrynLocalComposition variantComp = SalrynLocalComposition.Create(variantPaths);
            await variantComp.InitializeDatabaseAsync().ConfigureAwait(false);
            // Repeat full initialization and explicit seeder invocation
            await variantComp.InitializeDatabaseAsync().ConfigureAwait(false);
            new DatabaseSeeder(variantComp.ConnectionFactory).SeedDefaultData();

            int totalUnits = QueryInt(variantPaths.DatabasePath, "SELECT COUNT(*) FROM units;");
            int reamSemanticCount = QueryInt(variantPaths.DatabasePath, "SELECT COUNT(*) FROM units WHERE LOWER(TRIM(name)) = 'ream';");
            int rmAbbrevCount = QueryInt(variantPaths.DatabasePath, "SELECT COUNT(*) FROM units WHERE LOWER(TRIM(COALESCE(abbreviation, ''))) = 'rm';");
            string prodUnitId = QueryString(variantPaths.DatabasePath, $"SELECT unit_id FROM products WHERE id = '{prodId}';");

            Require(totalUnits == 34, $"R06-R2 ({variantCase}): expected 34 units after full init + repeat seed, found {totalUnits}.");
            Require(reamSemanticCount == 1, $"R06-R2 ({variantCase}): expected exactly 1 semantic Ream, found {reamSemanticCount}.");
            Require(rmAbbrevCount == 1, $"R06-R2 ({variantCase}): expected exactly 1 'rm' abbreviation, found {rmAbbrevCount}.");
            Require(prodUnitId == customAliasId, $"R06-R2 ({variantCase}): product FK to existing alias ID must be preserved.");
            Require(QueryString(variantPaths.DatabasePath, "PRAGMA foreign_key_check;") == string.Empty, $"R06-R2 ({variantCase}): FK check failed.");
            Require(QueryString(variantPaths.DatabasePath, "PRAGMA integrity_check;") == "ok", $"R06-R2 ({variantCase}): integrity check failed.");
        }

        // R06-B..E: Incompatible collisions must throw, roll back, and NOT record version 33.
        (string CaseName, string InsertSql)[] incompatibleCases =
        {
            ("r06-incompat-flag", "INSERT INTO units (id, name, abbreviation, allows_decimal_quantity, is_active) VALUES ('99999999-9999-9999-9999-999999999201', 'Ream', 'rm', 1, 1);"),
            ("r06-incompat-inactive", "INSERT INTO units (id, name, abbreviation, allows_decimal_quantity, is_active) VALUES ('99999999-9999-9999-9999-999999999202', 'Ream', 'rm', 0, 0);"),
            ("r06-incompat-id", "INSERT INTO units (id, name, abbreviation, allows_decimal_quantity, is_active) VALUES ('00000000-0000-0000-0000-000000000109', 'CustomWidget', 'cw', 0, 1);"),
            ("r06-incompat-abbrev", "INSERT INTO units (id, name, abbreviation, allows_decimal_quantity, is_active) VALUES ('99999999-9999-9999-9999-999999999204', 'CustomMetric', 'RM', 0, 1);")
        };

        foreach (var (caseName, insertSql) in incompatibleCases)
        {
            DbPaths badPaths = CreateLabPaths(labRoot, caseName);
            badPaths.EnsureDirectories();
            SqliteConnectionFactory badFactory = new(badPaths);
            new MigrationRunner(badFactory, GetMigrationsThrough32()).RunPendingMigrations();
            using (SqliteConnection conn = badFactory.CreateConnection())
            {
                conn.Open();
                SqlitePragma.Apply(conn);
                using SqliteTransaction tx = conn.BeginTransaction();
                Exec(conn, tx, insertSql);
                tx.Commit();
            }

            int preCount = QueryInt(badPaths.DatabasePath, "SELECT COUNT(*) FROM units;");
            bool threw = false;
            try
            {
                new MigrationRunner(badFactory, GetMigrationsThrough32().Concat(new IDatabaseMigration[] { new GeneralMerchandiseUnitsExpansionMigration() }))
                    .RunPendingMigrations();
            }
            catch (InvalidOperationException)
            {
                threw = true;
            }

            Require(threw, $"Expected Migration 33 to refuse incompatible case '{caseName}'.");
            Require(QueryInt(badPaths.DatabasePath, "SELECT MAX(version) FROM schema_migrations;") == 32,
                $"Migration 33 must NOT be recorded after failure in '{caseName}'.");
            Require(QueryInt(badPaths.DatabasePath, "SELECT COUNT(*) FROM units;") == preCount,
                $"Migration 33 rollback must leave unit count unchanged in '{caseName}'.");
        }

        Console.WriteLine("[GM-RC2-UOM] 4. UOM-R06 Migration 33 collision checks PASS (compatible preserved; flag/inactive/ID/abbreviation collisions refused with rollback and no v33 advancement).");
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

    private static async Task VerifyR01ProcurementAndLpiEnforcementAsync(string labRoot)
    {
        DbPaths paths = CreateLabPaths(labRoot, "r01-procurement-lpi");
        SalrynLocalComposition comp = SalrynLocalComposition.Create(paths);
        await comp.InitializeDatabaseAsync().ConfigureAwait(false);

        Guid requesterId = Guid.NewGuid();
        Guid approverId = Guid.NewGuid();
        using (SqliteConnection conn = comp.ConnectionFactory.CreateConnection())
        {
            conn.Open();
            SqlitePragma.Apply(conn);
            using SqliteTransaction tx = conn.BeginTransaction();
            string now = DateTimeOffset.UtcNow.ToString("O");
            Exec(conn, tx, "INSERT INTO users (id, username, display_name, password_hash, role_id, status, created_at) VALUES ($id, 'lpi_req', 'LPI Req', 'h', $r, 1, $now);",
                ("$id", requesterId.ToString("D")), ("$r", DefaultSeedData.AdminRoleId), ("$now", now));
            Exec(conn, tx, "INSERT INTO users (id, username, display_name, password_hash, role_id, status, created_at) VALUES ($id, 'lpi_app', 'LPI App', 'h', $r, 1, $now);",
                ("$id", approverId.ToString("D")), ("$r", DefaultSeedData.AdminRoleId), ("$now", now));
            tx.Commit();
        }

        Guid reamId = Guid.Parse("00000000-0000-0000-0000-000000000109");
        Guid yardId = Guid.Parse("00000000-0000-0000-0000-000000000134");
        ProductManagementApiService prodSvc = new(comp);
        var reamProd = RequireSuccess(await prodSvc.CreateAsync(new ProductManagementWriteRequest("A4 Ream LPI", "4801110000001", reamId, null, null, 250m, 180m, 2m)).ConfigureAwait(false), "R01.CreateReam");
        var yardProd = RequireSuccess(await prodSvc.CreateAsync(new ProductManagementWriteRequest("Clear Yard LPI", "4801110000002", yardId, null, null, 50m, 30m, 1.5m)).ConfigureAwait(false), "R01.CreateYard");

        SqliteProcureToPayService lpi = new(comp.ConnectionFactory);
        var supplier = RequireSuccess(await lpi.CreateSupplierAsync(new CreateLpiSupplierRequest(
            "SUP-UOM", "GM Paper Supply", "Juan", "09170000001", "sup@example.com", "Manila", "123-456", 30, 3, null, approverId)).ConfigureAwait(false), "R01.Supplier");

        // 1. PR create fractional Ream rejected, 0 PR rows created
        var badPr = await lpi.CreatePurchaseRequisitionAsync(new CreatePurchaseRequisitionRequest(
            "Store", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(3)), "Normal", "Restock", null, true,
            new[] { new CreatePurchaseRequisitionLineInput(reamProd.Product.Id, null, "A4 Ream LPI", null, PurchaseClassifications.Resale, "Ream", 500L, 18000L, supplier.Id, null, null) },
            requesterId)).ConfigureAwait(false);
        Require(badPr.IsFailure && badPr.ErrorDetail.Code == "Lpi.Requisition.FractionalQuantityNotAllowed", $"R01 PR fractional Ream should fail, got {badPr.ErrorDetail.Code}");
        Require(QueryInt(paths.DatabasePath, "SELECT COUNT(*) FROM purchase_requisitions;") == 0, "Rejected PR must leave 0 PR rows.");

        // 2. Valid whole Ream PR created, fractional approval override rejected
        var validPr = RequireSuccess(await lpi.CreatePurchaseRequisitionAsync(new CreatePurchaseRequisitionRequest(
            "Store", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(3)), "Normal", "Restock", null, true,
            new[] { new CreatePurchaseRequisitionLineInput(reamProd.Product.Id, null, "A4 Ream LPI", null, PurchaseClassifications.Resale, "Ream", 2000L, 18000L, supplier.Id, null, null) },
            requesterId)).ConfigureAwait(false), "R01.ValidReamPr");

        var badApprove = await lpi.ReviewPurchaseRequisitionAsync(new ReviewPurchaseRequisitionRequest(
            validPr.Id, "Approve", "Partial", new[] { new ReviewPurchaseRequisitionLineDecision(validPr.Lines[0].Id, 1500L) }, approverId)).ConfigureAwait(false);
        Require(badApprove.IsFailure && badApprove.ErrorDetail.Code == "Lpi.Requisition.FractionalQuantityNotAllowed",
            $"R01 fractional approval override should fail, got {badApprove.ErrorDetail.Code}");

        // 3. PO create fractional Ream rejected
        var badPo = await lpi.CreatePurchaseOrderAsync(new CreatePurchaseOrderRequest(
            supplier.Id, null, DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)), null, 30, 0L, null, "Direct restock PO", true,
            new[] { new CreatePurchaseOrderLineInput(null, reamProd.Product.Id, null, "A4 Ream LPI", PurchaseClassifications.Resale, "Ream", 1500L, 18000L, 0L, 0, null) },
            approverId)).ConfigureAwait(false);
        Require(badPo.IsFailure && badPo.ErrorDetail.Code == "Lpi.PurchaseOrder.FractionalQuantityNotAllowed",
            $"R01 fractional PO should fail, got {badPo.ErrorDetail.Code}");

        // 4. Valid 2-Ream PO -> fractional 0.5 Ream RR rejected with 0 stock/RR written
        var validPo = RequireSuccess(await lpi.CreatePurchaseOrderAsync(new CreatePurchaseOrderRequest(
            supplier.Id, null, DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)), null, 30, 0L, null, "Direct restock PO", true,
            new[] { new CreatePurchaseOrderLineInput(null, reamProd.Product.Id, null, "A4 Ream LPI", PurchaseClassifications.Resale, "Ream", 2000L, 18000L, 0L, 0, null) },
            approverId)).ConfigureAwait(false), "R01.ValidReamPo");

        var badRr = await lpi.CreateReceivingReportAsync(new CreateReceivingReportRequest(
            validPo.Id, null, "DR-BAD-01", null, null, null, true, null, null, null, null,
            new[] { new CreateReceivingReportLineInput(validPo.Lines[0].Id, 500L, 500L, 0L, null, null, null, null) },
            requesterId)).ConfigureAwait(false);
        Require(badRr.IsFailure && badRr.ErrorDetail.Code == "Lpi.Receiving.FractionalQuantityNotAllowed",
            $"R01 fractional RR should fail, got {badRr.ErrorDetail.Code}");
        Require(QueryInt(paths.DatabasePath, "SELECT stock_on_hand_x1000 FROM products WHERE id = '" + reamProd.Product.Id.ToString("D") + "';") == 0,
            "Rejected fractional RR must not modify stock.");

        // 5. Valid 2-Ream RR succeeds -> fractional 0.5 Ream stock count and 0.5 Ream supplier return rejected
        var validRr = RequireSuccess(await lpi.CreateReceivingReportAsync(new CreateReceivingReportRequest(
            validPo.Id, null, "DR-OK-01", null, null, null, true, null, null, null, null,
            new[] { new CreateReceivingReportLineInput(validPo.Lines[0].Id, 2000L, 2000L, 0L, null, null, null, null) },
            requesterId)).ConfigureAwait(false), "R01.ValidReamRr");

        var badCount = await lpi.RecordStockCountAdjustmentAsync(new RecordStockCountAdjustmentRequest(
            reamProd.Product.Id, null, 500L, "CYCLE_COUNT", "Bad fractional count", requesterId, approverId)).ConfigureAwait(false);
        Require(badCount.IsFailure && badCount.ErrorDetail.Code == "Lpi.Adjustment.FractionalQuantityNotAllowed",
            $"R01 fractional stock count should fail, got {badCount.ErrorDetail.Code}");

        var badReturn = await lpi.CreateSupplierReturnAsync(new CreateSupplierReturnRequest(
            validRr.Id, null, "Damaged", new[] { new CreateSupplierReturnLineInput(validRr.Lines[0].Id, 500L, "Bad fractional return") },
            requesterId, approverId)).ConfigureAwait(false);
        Require(badReturn.IsFailure && badReturn.ErrorDetail.Code == "Lpi.SupplierReturn.FractionalQuantityNotAllowed",
            $"R01 fractional supplier return should fail, got {badReturn.ErrorDetail.Code}");

        // 6. Positive measurement path: fractional Yard PR -> Approve -> PO -> RR -> Stock Count -> Return succeeds
        var yardPr = RequireSuccess(await lpi.CreatePurchaseRequisitionAsync(new CreatePurchaseRequisitionRequest(
            "Store", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(3)), "Normal", "Yard stock", null, true,
            new[] { new CreatePurchaseRequisitionLineInput(yardProd.Product.Id, null, "Clear Yard LPI", null, PurchaseClassifications.Resale, "Yard", 5500L, 3000L, supplier.Id, null, null) },
            requesterId)).ConfigureAwait(false), "R01.YardPr");
        RequireSuccess(await lpi.ReviewPurchaseRequisitionAsync(new ReviewPurchaseRequisitionRequest(
            yardPr.Id, "Approve", "Approved 4.5 yd", new[] { new ReviewPurchaseRequisitionLineDecision(yardPr.Lines[0].Id, 4500L) }, approverId)).ConfigureAwait(false), "R01.YardApprove");
        var yardPo = RequireSuccess(await lpi.CreatePurchaseOrderAsync(new CreatePurchaseOrderRequest(
            supplier.Id, yardPr.Id, DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)), null, 30, 0L, null, null, true,
            new[] { new CreatePurchaseOrderLineInput(yardPr.Lines[0].Id, yardProd.Product.Id, null, "Clear Yard LPI", PurchaseClassifications.Resale, "Yard", 4500L, 3000L, 0L, 0, null) },
            approverId)).ConfigureAwait(false), "R01.YardPo");
        var yardRr = RequireSuccess(await lpi.CreateReceivingReportAsync(new CreateReceivingReportRequest(
            yardPo.Id, null, "DR-YD-01", null, null, null, true, null, null, null, null,
            new[] { new CreateReceivingReportLineInput(yardPo.Lines[0].Id, 4500L, 4500L, 0L, null, null, null, null) },
            requesterId)).ConfigureAwait(false), "R01.YardRr");
        RequireSuccess(await lpi.RecordStockCountAdjustmentAsync(new RecordStockCountAdjustmentRequest(
            yardProd.Product.Id, null, 4250L, "TRIM", "Trimmed 0.25 yd", requesterId, approverId)).ConfigureAwait(false), "R01.YardCount");
        RequireSuccess(await lpi.CreateSupplierReturnAsync(new CreateSupplierReturnRequest(
            yardRr.Id, null, "Defect", new[] { new CreateSupplierReturnLineInput(yardRr.Lines[0].Id, 1250L, "Defective 1.25 yd") },
            requesterId, approverId)).ConfigureAwait(false), "R01.YardReturn");

        Console.WriteLine("[GM-RC2-UOM] 6. UOM-R01 Procurement & LPI enforcement PASS (PR/Approve/PO/RR/Count/Return discrete rejected cleanly; fractional Yard end-to-end PASS).");
    }

    private static async Task VerifyR02CustomerOrdersAndQuotationsAsync(string labRoot)
    {
        DbPaths paths = CreateLabPaths(labRoot, "r02-orders-quotes");
        SalrynLocalComposition comp = SalrynLocalComposition.Create(paths);
        await comp.InitializeDatabaseAsync().ConfigureAwait(false);

        Guid userId = Guid.NewGuid();
        using (SqliteConnection conn = comp.ConnectionFactory.CreateConnection())
        {
            conn.Open();
            SqlitePragma.Apply(conn);
            using SqliteTransaction tx = conn.BeginTransaction();
            string now = DateTimeOffset.UtcNow.ToString("O");
            Exec(conn, tx, "INSERT INTO users (id, username, display_name, password_hash, role_id, status, created_at) VALUES ($id, 'co_user', 'CO User', 'h', $r, 1, $now);",
                ("$id", userId.ToString("D")), ("$r", DefaultSeedData.AdminRoleId), ("$now", now));
            tx.Commit();
        }

        Guid reamId = Guid.Parse("00000000-0000-0000-0000-000000000109");
        Guid yardId = Guid.Parse("00000000-0000-0000-0000-000000000134");
        ProductManagementApiService prodSvc = new(comp);
        var reamProd = RequireSuccess(await prodSvc.CreateAsync(new ProductManagementWriteRequest("Bond Ream CO", "4802220000001", reamId, null, null, 220m, 170m, 1m)).ConfigureAwait(false), "R02.Ream");
        var yardProd = RequireSuccess(await prodSvc.CreateAsync(new ProductManagementWriteRequest("Vinyl Yard CO", "4802220000002", yardId, null, null, 80m, 50m, 1.5m)).ConfigureAwait(false), "R02.Yard");

        SqliteCustomerOrdersAndQuotesService coSvc = new(comp.ConnectionFactory);

        // Reject fractional Ream quotation & mismatched unit snapshot
        var badQuoteQty = await coSvc.CreateQuotationAsync(userId, "CO User", new CreateCustomerQuotationRequest("Client A", null, null, 0L, null,
            new[] { new CreateCustomerQuotationLineRequest(reamProd.Product.Id, "Bond Ream CO", null, "Ream", 500L, 22000L, 0L) })).ConfigureAwait(false);
        Require(badQuoteQty.IsFailure && badQuoteQty.ErrorDetail.Code == "Quotation.FractionalQuantityNotAllowed", $"R02 bad quote qty: {badQuoteQty.ErrorDetail.Code}");

        var badQuoteUnit = await coSvc.CreateQuotationAsync(userId, "CO User", new CreateCustomerQuotationRequest("Client A", null, null, 0L, null,
            new[] { new CreateCustomerQuotationLineRequest(reamProd.Product.Id, "Bond Ream CO", null, "Piece", 2000L, 22000L, 0L) })).ConfigureAwait(false);
        Require(badQuoteUnit.IsFailure && badQuoteUnit.ErrorDetail.Code == "Quotation.UnitSnapshotMismatch", $"R02 bad quote unit: {badQuoteUnit.ErrorDetail.Code}");

        // Reject fractional Ream order & mismatched unit snapshot
        var badOrderQty = await coSvc.CreateOrderAsync(userId, "CO User", new CreateCustomerOrderRequest(null, "Client B", null, null, null,
            new[] { new CreateCustomerOrderLineRequest(reamProd.Product.Id, "Bond Ream CO", null, "Ream", 500L, 22000L) })).ConfigureAwait(false);
        Require(badOrderQty.IsFailure && badOrderQty.ErrorDetail.Code == "CustomerOrder.FractionalQuantityNotAllowed", $"R02 bad order qty: {badOrderQty.ErrorDetail.Code}");

        var badOrderUnit = await coSvc.CreateOrderAsync(userId, "CO User", new CreateCustomerOrderRequest(null, "Client B", null, null, null,
            new[] { new CreateCustomerOrderLineRequest(reamProd.Product.Id, "Bond Ream CO", null, "Box", 2000L, 22000L) })).ConfigureAwait(false);
        Require(badOrderUnit.IsFailure && badOrderUnit.ErrorDetail.Code == "CustomerOrder.UnitSnapshotMismatch", $"R02 bad order unit: {badOrderUnit.ErrorDetail.Code}");

        // Positive: valid Ream + fractional Yard quotation & order succeed with canonical authoritative unit snapshot
        var okQuote = RequireSuccess(await coSvc.CreateQuotationAsync(userId, "CO User", new CreateCustomerQuotationRequest("Client C", null, null, 0L, null,
            new[]
            {
                new CreateCustomerQuotationLineRequest(reamProd.Product.Id, "Bond Ream CO", null, "ream", 2000L, 22000L, 0L),
                new CreateCustomerQuotationLineRequest(yardProd.Product.Id, "Vinyl Yard CO", null, "yard", 1500L, 8000L, 0L)
            })).ConfigureAwait(false), "R02.ValidQuote");
        Require(okQuote.Lines[0].UnitNameSnapshot == "Ream" && okQuote.Lines[1].UnitNameSnapshot == "Yard", "Quotation must persist canonical authoritative unit name.");

        var okOrder = RequireSuccess(await coSvc.CreateOrderAsync(userId, "CO User", new CreateCustomerOrderRequest(null, "Client C", null, null, null,
            new[]
            {
                new CreateCustomerOrderLineRequest(reamProd.Product.Id, "Bond Ream CO", null, "ream", 2000L, 22000L),
                new CreateCustomerOrderLineRequest(yardProd.Product.Id, "Vinyl Yard CO", null, "yard", 1500L, 8000L)
            })).ConfigureAwait(false), "R02.ValidOrder");
        Require(okOrder.Lines[0].UnitNameSnapshot == "Ream" && okOrder.Lines[1].UnitNameSnapshot == "Yard", "Order must persist canonical authoritative unit name.");

        Console.WriteLine("[GM-RC2-UOM] 7. UOM-R02 Customer Orders & Quotations PASS (fractional discrete & mismatched unit snapshot rejected; valid discrete+measurement persisted with authoritative unit).");
    }

    private static async Task VerifyR03ProductUnitEditFenceAndSharedCheckoutBoundaryAsync(string labRoot)
    {
        DbPaths paths = CreateLabPaths(labRoot, "r03-unit-fence");
        SalrynLocalComposition comp = SalrynLocalComposition.Create(paths);
        await comp.InitializeDatabaseAsync().ConfigureAwait(false);

        Guid userId = Guid.NewGuid();
        using (SqliteConnection conn = comp.ConnectionFactory.CreateConnection())
        {
            conn.Open();
            SqlitePragma.Apply(conn);
            using SqliteTransaction tx = conn.BeginTransaction();
            string now = DateTimeOffset.UtcNow.ToString("O");
            Exec(conn, tx, "INSERT INTO users (id, username, display_name, password_hash, role_id, status, created_at) VALUES ($id, 'r03_user', 'R03 User', 'h', $r, 1, $now);",
                ("$id", userId.ToString("D")), ("$r", DefaultSeedData.AdminRoleId), ("$now", now));
            Exec(conn, tx, "INSERT INTO store_settings (id, store_name, currency_label, receipt_width_mm, tax_mode_enabled, shift_mode_enabled, allow_negative_stock, created_at, updated_at) VALUES ('00000000-0000-0000-0000-000000000501', 'R03 Store', 'PHP', 80, 0, 1, 0, $now, $now);", ("$now", now));
            tx.Commit();
        }

        LocalApiSession session = new("sess-r03", userId, "r03_user", "R03 User", "Admin", Guid.Parse(DefaultSeedData.AdminRoleId), UserStatus.Active, DefaultSeedData.AdminPermissions, DateTimeOffset.UtcNow);
        Guid reamId = Guid.Parse("00000000-0000-0000-0000-000000000109");
        Guid yardId = Guid.Parse("00000000-0000-0000-0000-000000000134");
        Guid rollId = Guid.Parse("00000000-0000-0000-0000-000000000113");

        ProductManagementApiService prodSvc = new(comp);
        InventoryManagementApiService invSvc = new(comp);

        // Eligible zero-stock, no-history product: unit change Yard -> Ream MUST succeed
        var cleanProd = RequireSuccess(await prodSvc.CreateAsync(new ProductManagementWriteRequest("Clean Zero Stock", "4803330000001", yardId, null, null, 50m, 30m, 2m)).ConfigureAwait(false), "R03.CleanCreate");
        var eligibleUpdate = RequireSuccess(await prodSvc.UpdateAsync(cleanProd.Product.Id, new ProductManagementWriteRequest("Clean Zero Stock", "4803330000001", reamId, null, null, 50m, 30m, 2m)).ConfigureAwait(false), "R03.EligibleUnitChange");
        Require(eligibleUpdate.Product.UnitName == "Ream", "Eligible zero-stock/no-history unit edit must succeed.");

        // Stocked product: unit change Yard -> Ream MUST be refused transactionally
        var stockedProd = RequireSuccess(await prodSvc.CreateAsync(new ProductManagementWriteRequest("Stocked Yard Item", "4803330000002", yardId, null, null, 50m, 30m, 2m)).ConfigureAwait(false), "R03.StockedCreate");
        RequireSuccess(await invSvc.StockInAsync(new StockInRequest(stockedProd.Product.Id, 10.5m, "Opening", "REF-1"), session).ConfigureAwait(false), "R03.StockIn");

        var blockedUpdate = await prodSvc.UpdateAsync(stockedProd.Product.Id, new ProductManagementWriteRequest("Stocked Yard Item", "4803330000002", reamId, null, null, 50m, 30m, 2m)).ConfigureAwait(false);
        Require(blockedUpdate.IsFailure && blockedUpdate.ErrorDetail.Code == "Products.UnitChangeBlockedByStockOrHistory",
            $"Expected unit change block on stocked product, got: {blockedUpdate.ErrorDetail.Code}");

        // Zero-stock product with open customer order commitment: unit change MUST also be refused
        var committedProd = RequireSuccess(await prodSvc.CreateAsync(new ProductManagementWriteRequest("Committed Item", "4803330000003", reamId, null, null, 200m, 150m, 1m)).ConfigureAwait(false), "R03.CommittedCreate");
        SqliteCustomerOrdersAndQuotesService coSvc = new(comp.ConnectionFactory);
        RequireSuccess(await coSvc.CreateOrderAsync(userId, "R03 User", new CreateCustomerOrderRequest(null, "Buyer", null, null, null,
            new[] { new CreateCustomerOrderLineRequest(committedProd.Product.Id, "Committed Item", null, "Ream", 2000L, 20000L) })).ConfigureAwait(false), "R03.OpenOrder");

        var blockedByCommitment = await prodSvc.UpdateAsync(committedProd.Product.Id, new ProductManagementWriteRequest("Committed Item", "4803330000003", rollId, null, null, 200m, 150m, 1m)).ConfigureAwait(false);
        Require(blockedByCommitment.IsFailure && blockedByCommitment.ErrorDetail.Code == "Products.UnitChangeBlockedByStockOrHistory",
            $"Expected unit change block on open-commitment product, got: {blockedByCommitment.ErrorDetail.Code}");

        // Shared TrustedPosCheckoutSaleBuilder direct check (stale-cart bypass defense for Remote/Host checkout)
        var builder = new TrustedPosCheckoutSaleBuilder(comp.ProductReadRepository);
        var directFractional = await builder.BuildAsync(new PosCheckoutApplicationRequest(
            CashierUserId: userId,
            CashierSessionId: Guid.NewGuid(),
            ReceiptNumber: "SLRN-R03-0001",
            Lines: new[] { new PosCheckoutLineInput(cleanProd.Product.Id, "Clean Zero Stock", "4803330000001", "Ream", 500L, 5000L, 3000L, 0L, false, ProductTaxClassification.Vatable) },
            Payments: new[] { new PosCheckoutPaymentInput(PaymentMethod.Cash, 2500L) },
            SaleDiscountCents: 0L,
            TaxCents: 0L,
            ReceiptSnapshot: null,
            SaleDate: DateTimeOffset.UtcNow,
            CashierDisplayName: "R03 User")).ConfigureAwait(false);
        Require(directFractional.IsFailure && directFractional.ErrorDetail.Code == "CheckoutBoundary.FractionalQuantityNotAllowed",
            $"Expected shared checkout builder to reject fractional discrete qty, got: {directFractional.ErrorDetail.Code}");

        Console.WriteLine("[GM-RC2-UOM] 8. UOM-R03 Product unit-edit fence & shared checkout boundary PASS.");
    }

    private static async Task VerifyR04LegacyFractionalCountCompatibilityAsync(string labRoot)
    {
        DbPaths paths = CreateLabPaths(labRoot, "r04-legacy-fractional");
        paths.EnsureDirectories();
        SqliteConnectionFactory factory = new(paths);
        new MigrationRunner(factory, GetMigrationsThrough32()).RunPendingMigrations();

        Guid userId = Guid.NewGuid();
        Guid legacyProdId = Guid.NewGuid();
        Guid legacySaleId = Guid.NewGuid();
        string pieceId = "00000000-0000-0000-0000-000000000101";
        string now = "2026-11-30T10:00:00.0000000Z";

        using (SqliteConnection conn = factory.CreateConnection())
        {
            conn.Open();
            SqlitePragma.Apply(conn);
            using SqliteTransaction tx = conn.BeginTransaction();
            foreach (var u in OriginalEightUnits)
            {
                Exec(conn, tx, "INSERT INTO units (id, name, abbreviation, allows_decimal_quantity, is_active) VALUES ($id, $n, $a, $d, 1);",
                    ("$id", u.Id), ("$n", u.Name), ("$a", u.Abbreviation), ("$d", u.AllowsDecimal ? 1 : 0));
            }
            Exec(conn, tx, "INSERT INTO roles (id, name, is_system_role, created_at) VALUES ($id, 'Admin', 1, $now);", ("$id", DefaultSeedData.AdminRoleId), ("$now", now));
            Exec(conn, tx, "INSERT INTO users (id, username, display_name, password_hash, role_id, status, created_at) VALUES ($id, 'r04_admin', 'R04 Admin', 'h', $r, 1, $now);",
                ("$id", userId.ToString("D")), ("$r", DefaultSeedData.AdminRoleId), ("$now", now));
            Exec(conn, tx, "INSERT INTO store_settings (id, store_name, currency_label, receipt_width_mm, tax_mode_enabled, shift_mode_enabled, allow_negative_stock, created_at, updated_at) VALUES ('00000000-0000-0000-0000-000000000501', 'Legacy Store', 'PHP', 80, 0, 1, 0, $now, $now);", ("$now", now));

            // Legacy RC1 Piece product with 0.5 stock and 1.5 reorder level + historical 0.5 Piece sale & movement
            Exec(conn, tx, """
                INSERT INTO products (id, sku, barcode, name, unit_id, cost_price_cents, selling_price_cents, stock_on_hand_x1000, reorder_level_x1000, track_stock, allow_discount, is_active, created_at)
                VALUES ($id, 'LEG-PC-1', '4804440000001', 'Legacy Fractional Piece', $u, 500, 1000, 500, 1500, 1, 1, 1, $now);
                """, ("$id", legacyProdId.ToString("D")), ("$u", pieceId), ("$now", now));
            Exec(conn, tx, """
                INSERT INTO sales (id, receipt_no, sale_date, cashier_user_id, subtotal_cents, discount_cents, tax_cents, total_cents, amount_paid_cents, change_cents, status, created_at)
                VALUES ($sid, 'SLRN-LEG-0001', $now, $uid, 500, 0, 0, 500, 500, 0, $status, $now);
                """, ("$sid", legacySaleId.ToString("D")), ("$now", now), ("$uid", userId.ToString("D")), ("$status", (int)SaleStatus.Completed));
            Exec(conn, tx, """
                INSERT INTO sale_items (id, sale_id, product_id, product_name_snapshot, barcode_snapshot, unit_name_snapshot, qty_x1000, unit_price_cents, discount_cents, line_total_cents)
                VALUES ($iid, $sid, $pid, 'Legacy Fractional Piece', '4804440000001', 'Piece', 500, 1000, 0, 500);
                """, ("$iid", Guid.NewGuid().ToString("D")), ("$sid", legacySaleId.ToString("D")), ("$pid", legacyProdId.ToString("D")));
            Exec(conn, tx, """
                INSERT INTO stock_movements (id, product_id, movement_type, qty_change_x1000, cost_price_cents, reference_type, reference_id, reason, user_id, created_at)
                VALUES ($mid, $pid, $movType, -500, 500, 'SALE', $sid, 'Legacy RC1 sale', $uid, $now);
                """, ("$mid", Guid.NewGuid().ToString("D")), ("$pid", legacyProdId.ToString("D")), ("$movType", (int)StockMovementType.Sale), ("$sid", legacySaleId.ToString("D")), ("$uid", userId.ToString("D")), ("$now", now));
            tx.Commit();
        }

        // Upgrade to v33: legacy fractional stock (500), reorder (1500), and sale must be preserved untouched
        SalrynLocalComposition comp = SalrynLocalComposition.Create(paths);
        await comp.InitializeDatabaseAsync().ConfigureAwait(false);
        Require(QueryInt(paths.DatabasePath, $"SELECT stock_on_hand_x1000 FROM products WHERE id = '{legacyProdId:D}';") == 500, "Legacy 0.5 Piece stock must be preserved.");
        Require(QueryInt(paths.DatabasePath, $"SELECT reorder_level_x1000 FROM products WHERE id = '{legacyProdId:D}';") == 1500, "Legacy 1.5 Piece reorder must be preserved.");

        LocalApiSession session = new("sess-r04", userId, "r04_admin", "R04 Admin", "Admin", Guid.Parse(DefaultSeedData.AdminRoleId), UserStatus.Active, DefaultSeedData.AdminPermissions, DateTimeOffset.UtcNow);
        ProductManagementApiService prodSvc = new(comp);
        InventoryManagementApiService invSvc = new(comp);

        // 1. Unrelated product edit (price/name) retaining unchanged legacy reorder level 1.5 MUST succeed
        var unrelatedEdit = RequireSuccess(await prodSvc.UpdateAsync(legacyProdId, new ProductManagementWriteRequest(
            "Legacy Fractional Piece Renamed", "4804440000001", Guid.Parse(pieceId), null, null, 12.00m, 5.00m, 1.5m)).ConfigureAwait(false), "R04.UnrelatedEdit");
        Require(unrelatedEdit.Product.SellingPrice == 12.00m && unrelatedEdit.Product.ReorderLevel == 1.5m, "Unrelated edit must preserve unchanged legacy reorder.");

        // 2. Changing reorder level to a NEW fractional value (2.5) MUST be rejected
        var newBadReorder = await prodSvc.UpdateAsync(legacyProdId, new ProductManagementWriteRequest(
            "Legacy Fractional Piece Renamed", "4804440000001", Guid.Parse(pieceId), null, null, 12.00m, 5.00m, 2.5m)).ConfigureAwait(false);
        Require(newBadReorder.IsFailure && newBadReorder.ErrorDetail.Code == "Products.FractionalQuantityNotAllowed", "New fractional reorder on Piece must be rejected.");

        // 3. New fractional stock-in (0.5) and non-clearing fractional removal (0.3 leaving 0.2) MUST be rejected
        var badStockIn = await invSvc.StockInAsync(new StockInRequest(legacyProdId, 0.5m, "Bad fractional add", "REF-BAD"), session).ConfigureAwait(false);
        Require(badStockIn.IsFailure && badStockIn.ErrorDetail.Code == "Inventory.FractionalQuantityNotAllowed", "New fractional StockIn on Piece must be rejected.");

        var badPartialRemove = await invSvc.AdjustAsync(new StockAdjustmentRequest(legacyProdId, "remove", 0.3m, "Leaves 0.2", "ADJ-BAD"), session).ConfigureAwait(false);
        Require(badPartialRemove.IsFailure && badPartialRemove.ErrorDetail.Code == "Inventory.FractionalQuantityNotAllowed", "Non-clearing fractional removal must be rejected.");

        // 4. Audited exact residual clearance (remove 0.5 -> 0 whole stock) MUST succeed
        var clearResidual = RequireSuccess(await invSvc.AdjustAsync(new StockAdjustmentRequest(legacyProdId, "remove", 0.5m, "Audited legacy fractional residual clearance", "ADJ-CLR"), session).ConfigureAwait(false), "R04.ClearResidual");
        Require(clearResidual.Product.StockOnHand == 0m, "Audited residual clearance must yield 0 stock.");

        // 5. Historical fractional sale void reversal MUST succeed without being blocked by new discrete rule
        SaleVoidApiService voidSvc = new(comp);
        var voidRes = RequireSuccess(await voidSvc.VoidAsync(legacySaleId, new SaleVoidRequest("Customer return of legacy RC1 sale"), session).ConfigureAwait(false), "R04.VoidLegacySale");
        Require(voidRes.Sale.Status == "Voided", "Legacy fractional sale void must succeed.");
        Require(QueryInt(paths.DatabasePath, $"SELECT stock_on_hand_x1000 FROM products WHERE id = '{legacyProdId:D}';") == 500, "Void reversal must restore exact 500x1000 legacy quantity.");

        // 6. UOM-R04-R2: Deterministic stale-prevalidation interleaving on 2.5 Piece (2500 x1000)
        // First add 2 whole pieces -> 2500 (2.5 Piece), then submit two independently prevalidated
        // 0.5 removals directly to the write repository transaction. First MUST commit 2000; second MUST fail
        // transactionally without committing 1500.
        RequireSuccess(await invSvc.StockInAsync(new StockInRequest(legacyProdId, 2m, "Bring legacy stock to 2.5", "R04-R2-SETUP"), session).ConfigureAwait(false), "R04-R2.BringTo2Point5");
        Require(QueryInt(paths.DatabasePath, $"SELECT stock_on_hand_x1000 FROM products WHERE id = '{legacyProdId:D}';") == 2500, "Setup stock must be 2500 (2.5 Piece).");

        int movCountBefore = QueryInt(paths.DatabasePath, $"SELECT COUNT(*) FROM stock_movements WHERE product_id = '{legacyProdId:D}';");
        StockMovement staleRemoval1 = new()
        {
            Id = Guid.NewGuid(),
            ProductId = legacyProdId,
            MovementType = StockMovementType.AdjustmentRemove,
            QuantityChange = Quantity.FromX1000(500L).Value,
            ReferenceType = "POS_M6_STOCK_ADJUSTMENT",
            Reason = "First prevalidated 0.5 residual clearance",
            UserId = userId,
            CreatedAt = DateTimeOffset.UtcNow
        };
        StockMovement staleRemoval2 = new()
        {
            Id = Guid.NewGuid(),
            ProductId = legacyProdId,
            MovementType = StockMovementType.AdjustmentRemove,
            QuantityChange = Quantity.FromX1000(500L).Value,
            ReferenceType = "POS_M6_STOCK_ADJUSTMENT",
            Reason = "Second stale-prevalidated 0.5 removal",
            UserId = userId,
            CreatedAt = DateTimeOffset.UtcNow
        };

        Result firstCommit = await comp.InventoryWriteRepository.AddStockMovementAsync(staleRemoval1).ConfigureAwait(false);
        Require(firstCommit.IsSuccess, $"R04-R2 first 0.5 clearance from 2.5 must succeed, got: {firstCommit.Error}");

        Result secondCommit = await comp.InventoryWriteRepository.AddStockMovementAsync(staleRemoval2).ConfigureAwait(false);
        Require(secondCommit.IsFailure && secondCommit.ErrorDetail.Code == "Inventory.FractionalQuantityNotAllowed",
            $"R04-R2 second stale 0.5 removal after clearance to 2.0 must fail with Inventory.FractionalQuantityNotAllowed, got: {(secondCommit.IsSuccess ? "SUCCESS (DEFECT REPRODUCED)" : secondCommit.ErrorDetail.Code)}");

        int finalStock = QueryInt(paths.DatabasePath, $"SELECT stock_on_hand_x1000 FROM products WHERE id = '{legacyProdId:D}';");
        int movCountAfter = QueryInt(paths.DatabasePath, $"SELECT COUNT(*) FROM stock_movements WHERE product_id = '{legacyProdId:D}';");
        int bucketStock = QueryInt(paths.DatabasePath, $"SELECT quantity_x1000 FROM product_stock_buckets WHERE product_id = '{legacyProdId:D}' AND bucket_status = 'Available' LIMIT 1;");
        Require(finalStock == 2000, $"R04-R2 final stock must be 2000 (2.0 Piece), found {finalStock}.");
        Require(movCountAfter == movCountBefore + 1, $"R04-R2 movement count must increase by exactly 1, found {movCountAfter - movCountBefore}.");
        Require(bucketStock == 2000, $"R04-R2 available bucket stock must be 2000, found {bucketStock}.");

        Console.WriteLine("[GM-RC2-UOM] 9. UOM-R04 & UOM-R04-R2 Legacy fractional count compatibility + transactional interleaving PASS.");
    }

    private static async Task VerifyR05SubUnitAndMultiLineHalfCentDigitalCheckoutAsync(string labRoot)
    {
        DbPaths paths = CreateLabPaths(labRoot, "r05-subunit-halfcent");
        SalrynLocalComposition comp = SalrynLocalComposition.Create(paths);
        await comp.InitializeDatabaseAsync().ConfigureAwait(false);

        Guid userId = Guid.NewGuid();
        using (SqliteConnection conn = comp.ConnectionFactory.CreateConnection())
        {
            conn.Open();
            SqlitePragma.Apply(conn);
            using SqliteTransaction tx = conn.BeginTransaction();
            string now = DateTimeOffset.UtcNow.ToString("O");
            Exec(conn, tx, "INSERT INTO users (id, username, display_name, password_hash, role_id, status, created_at) VALUES ($id, 'r05_user', 'R05 User', 'h', $r, 1, $now);",
                ("$id", userId.ToString("D")), ("$r", DefaultSeedData.AdminRoleId), ("$now", now));
            Exec(conn, tx, "INSERT INTO store_settings (id, store_name, currency_label, receipt_width_mm, tax_mode_enabled, shift_mode_enabled, allow_negative_stock, created_at, updated_at) VALUES ('00000000-0000-0000-0000-000000000501', 'R05 Store', 'PHP', 80, 0, 1, 0, $now, $now);", ("$now", now));
            tx.Commit();
        }

        LocalApiSession session = new("sess-r05", userId, "r05_user", "R05 User", "Admin", Guid.Parse(DefaultSeedData.AdminRoleId), UserStatus.Active, DefaultSeedData.AdminPermissions, DateTimeOffset.UtcNow);
        Guid yardId = Guid.Parse("00000000-0000-0000-0000-000000000134");
        Guid footId = Guid.Parse("00000000-0000-0000-0000-000000000133");

        ProductManagementApiService prodSvc = new(comp);
        InventoryManagementApiService invSvc = new(comp);

        var itemA = RequireSuccess(await prodSvc.CreateAsync(new ProductManagementWriteRequest("Ribbon A Yard", "4805550000001", yardId, null, null, 10.01m, 5m, 0.1m)).ConfigureAwait(false), "R05.ItemA");
        var itemB = RequireSuccess(await prodSvc.CreateAsync(new ProductManagementWriteRequest("Cord B Foot", "4805550000002", footId, null, null, 10.01m, 5m, 0.1m)).ConfigureAwait(false), "R05.ItemB");

        // Exactly 0.5 sub-unit remaining stock on both measurement items
        RequireSuccess(await invSvc.StockInAsync(new StockInRequest(itemA.Product.Id, 0.5m, "Sub-unit stock", "R05-A"), session).ConfigureAwait(false), "R05.StockA");
        RequireSuccess(await invSvc.StockInAsync(new StockInRequest(itemB.Product.Id, 0.5m, "Sub-unit stock", "R05-B"), session).ConfigureAwait(false), "R05.StockB");

        HostOperatorApiServices hostOps = HostOperatorApiServices.Create(comp);
        RequireSuccess(await hostOps.CashierSessionService.OpenAsync(new OpenCashierSessionRequest(userId, Money.FromCents(50000), "R05 shift")).ConfigureAwait(false), "R05.Shift");

        // Old unrounded client sum (1001 cents) MUST be rejected as insufficient
        var underpaid = await hostOps.CheckoutService.SubmitAsync(userId, "R05 User", new HostOperatorCheckoutRequest(
            Lines: new[]
            {
                new HostOperatorCheckoutLineRequest(itemA.Product.Id, 500L),
                new HostOperatorCheckoutLineRequest(itemB.Product.Id, 500L)
            },
            Payments: new[] { new HostOperatorCheckoutPaymentRequest("GCash", 1001L) },
            ClientRequestId: Guid.NewGuid().ToString("D")), CancellationToken.None).ConfigureAwait(false);
        Require(!underpaid.Ok, "1001 cents GCash tender for two 0.5 x PHP 10.01 lines must be rejected as insufficient.");

        // Authoritative per-line rounded sum: 501 + 501 = 1002 cents (PHP 10.02) via GCash MUST succeed & deplete 0.5 stock to 0
        var exactGcash = await hostOps.CheckoutService.SubmitAsync(userId, "R05 User", new HostOperatorCheckoutRequest(
            Lines: new[]
            {
                new HostOperatorCheckoutLineRequest(itemA.Product.Id, 500L),
                new HostOperatorCheckoutLineRequest(itemB.Product.Id, 500L)
            },
            Payments: new[] { new HostOperatorCheckoutPaymentRequest("GCash", 1002L) },
            ClientRequestId: Guid.NewGuid().ToString("D")), CancellationToken.None).ConfigureAwait(false);
        Require(exactGcash.Ok && exactGcash.Checkout is not null && exactGcash.Checkout.TotalCents == 1002L,
            $"Expected 1002 cents GCash checkout success, got: {exactGcash.Code} - {exactGcash.Message}");
        Require(QueryInt(paths.DatabasePath, $"SELECT stock_on_hand_x1000 FROM products WHERE id = '{itemA.Product.Id:D}';") == 0, "Sub-unit Item A stock must be 0 after 0.5 sale.");
        Require(QueryInt(paths.DatabasePath, $"SELECT stock_on_hand_x1000 FROM products WHERE id = '{itemB.Product.Id:D}';") == 0, "Sub-unit Item B stock must be 0 after 0.5 sale.");

        string receiptSnap = QueryString(paths.DatabasePath, $"SELECT receipt_snapshot FROM sales WHERE id = '{exactGcash.Checkout!.SaleId}';");
        Require(receiptSnap.Contains("10.02", StringComparison.Ordinal), "Persisted receipt snapshot must reflect exact PHP 10.02 total.");

        Console.WriteLine("[GM-RC2-UOM] 10. UOM-R05 Sub-unit stock (0.5) & half-cent multi-line GCash tender (PHP 10.02) PASS.");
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
