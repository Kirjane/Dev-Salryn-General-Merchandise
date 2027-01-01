# GM-R1 Populated RC2 Upgrade Qualification

Mode: L1_SUPERVISED

Starting HEAD: `1b4bb68f34ffbebec5098ce8ff68db3ef515ada7`
Base (`feat/gm-rc2-uom`): `79c12f6f2a81be25b8cd02a686ab7426bc7c5bfb`
Branch: `kurt/gm-r1-inventory-reporting-ux`

## Scope

Qualified populated SQLite database upgrades from RC2 (migration v33) and pre-RC2 (migration v32) through migration v34 (`WarehouseLocationMigration`), covering:

- `GeneralMerchandiseUnitsExpansionMigration` (v33)
- `WarehouseLocationMigration` (v34)
- `MigrationRunner` transactional execution and `schema_migrations` recording
- `DatabaseInitializationOrchestrator` and `DatabaseSeeder` repeat initialization
- Inventory location and stock bucket provenance preservation
- Before/after inventory quantities, movement history, product valuation, and report reconciliation

## Disposable Fixture Details

All fixtures were created in isolated temporary directories (`/tmp/salryn-rc2-upgrade-*`) using actual project migrations (`v1..v33` for RC2, `v1..v32` for pre-RC2) and `DatabaseSeeder`. No production databases were touched.

Representative business data seeded before upgrade:
- Active operator user (`rc2-operator`)
- `RC2-ALLOC` (`Piece`, discrete): 25 units, cost 50.00, sell 75.00, explicit `MAIN-STORE` Available bucket = 25
- `RC2-QUAR` (`Kilogram`, decimal): 15.5 kg, cost 120.00, sell 180.00, `MAIN-STORE` Available = 12.5 kg + `QUARANTINE` Quarantined = 3.0 kg
- `RC2-LEGACY` (`Box`, discrete): 10 boxes, cost 250.00, sell 350.00, **0 `product_stock_buckets` rows** (historical stock without location provenance)
- `RC2-UNREC` (`Pack`, discrete): 20 packs, cost 30.00, sell 45.00, `MAIN-STORE` Available = 12 packs (8 packs unallocated/unreconciled)
- 5 historical `stock_movements` rows created under pre-v34 schema (no `location_id` column)

## Executed Commands & Results

| Suite | Command | Result |
|---|---|---|
| Existing Inventory & Reporting Regression | `dotnet run --project tests/Salryn.InventoryLocationChecks` | 444/444 PASS |
| Existing Procurement & Warehouse Receiving Regression | `dotnet run --project tests/Salryn.ProcurementChecks` | PASS (LPI runtime + 35/35 warehouse receiving) |
| Populated RC2 Upgrade & Recovery Qualification | `dotnet run --project tests/Salryn.Rc2UpgradeChecks` | 315/315 PASS |

### Row-Level Preservation Verification

In addition to aggregate totals, every scenario (S1 upgrade, S2 repeat initialization, S3 v32->v34 upgrade, S4 rollback & recovery, S5 interrupted rollback & recovery) captures and compares exact row-level before/after snapshots using `LEFT JOIN` queries (preventing silent omission of orphaned rows), deterministic `ORDER BY id`, explicit base-table row-count matching, and explicit referential integrity assertions:
- **Products** (all 21 persisted columns on `products` + `LEFT JOIN units`): `id`, `sku`, `barcode`, `name`, `description`, `category_id`, `brand_id`, `unit_id`, `supplier_id`, `cost_price_cents`, `selling_price_cents`, `wholesale_price_cents`, `stock_on_hand_x1000`, `reorder_level_x1000`, `track_stock`, `allow_discount`, `is_active`, `notes`, `tax_classification`, `created_at`, `updated_at`, plus explicit non-null `units.name` check.
- **Stock Movements** (all 11 persisted columns on `stock_movements`): `id`, `product_id`, `movement_type`, `qty_change_x1000`, `cost_price_cents`, `reference_type`, `reference_id`, `reason`, `user_id`, `created_at`, `location_id` (plus explicit verification that every historical pre-v34 row retains `location_id IS NULL`).
- **Stock Buckets** (all 6 persisted columns on `product_stock_buckets` + `LEFT JOIN inventory_locations`): `id`, `product_id`, `location_id`, `bucket_status`, `quantity_x1000`, `updated_at`, plus explicit non-null `inventory_locations.code` check.
- **Failure-Safe Disposable Cleanup**: Temporary SQLite fixture directories under `/tmp/salryn-rc2-upgrade-*` are tracked and removed in a `finally` block after `SqliteConnection.ClearAllPools()`, reporting cleanup only after deletion completes without masking original test failures.

### RC2 Upgrade Qualification Scenarios (`Salryn.Rc2UpgradeChecks`)

1. **Populated RC2 (v33 -> v34) Upgrade (32/32 PASS)**:
   - Upgrades `schema_migrations` from v33 to v34 (34 records).
   - Adds `stock_movements.location_id` (nullable) and creates `stock_transfers` table.
   - Inserts `WAREHOUSE` (`00000000-0000-0000-0000-000000000505`, `SellableStorage`, `is_active = 1`).
   - Preserves exact total `stock_on_hand_x1000`, cost valuation, selling valuation, bucket rows/totals, and movement counts/net quantities.
   - All 5 historical pre-v34 movements retain `location_id IS NULL`.
   - `RC2-LEGACY` retains 0 `product_stock_buckets` rows (no fabricated location assignment).
   - `InventoryOnHand` dataset flags `RC2-ALLOC` as `RECONCILED` (shop=25, warehouse=0), `RC2-UNREC` as `RECONCILIATION_REQUIRED` (shop='', warehouse=''), and `RC2-LEGACY` as `LEGACY_SHOP_POLICY` (total=10).
2. **Repeat Initialization / Idempotency (4/4 PASS)**:
   - 2nd and 3rd `InitializeDatabase()` calls succeed with `PendingMigrationCount == 0` and byte-identical database snapshot metrics.
3. **Pre-RC2 (v32 -> v33 -> v34) Upgrade (10/10 PASS)**:
   - Expands 8 legacy units to 34 GM units via v33 and applies v34 while preserving quantities, valuation, `NULL` historical movement locations, and 0-bucket legacy provenance.
4. **Incompatible Existing Warehouse & Recovery (12/12 PASS)**:
   - Pre-existing lowercase `'warehouse'` row with `location_type = 'Quarantine'` causes v34 to fail with `"Database initialization could not continue: Incompatible existing warehouse location."`.
   - Entire v34 transaction rolls back (no v34 record, no `location_id` column, no `stock_transfers` table, business data intact).
   - After remediating `location_type` to `'SellableStorage'`, re-running `InitializeDatabase()` succeeds cleanly, records v34, and preserves all data without duplicating `WAREHOUSE`.
5. **Interrupted Migration Rollback & Recovery (12/12 PASS)**:
   - Simulated mid-migration abort via `BEFORE INSERT` trigger on `inventory_locations` firing *after* `ALTER TABLE stock_movements ADD COLUMN location_id` and `CREATE TABLE stock_transfers`.
   - SQLite transactional rollback reverts both DDL changes and leaves DB at v33 with all business data intact.
   - After clearing the fault, re-running `InitializeDatabase()` succeeds cleanly and upgrades to v34.

## Limitations & Unresolved Risks

- **Historical 0-bucket reporting policy (`LEGACY_SHOP_POLICY`)**: While migration v34 does **not** create `product_stock_buckets` rows for historical 0-bucket products (`RC2-LEGACY` remains at 0 buckets in SQLite), `PreCrystalReportDatasetService.Inventory.cs` currently projects 0-bucket products under `LEGACY_SHOP_POLICY` with `shopQuantity = stock_on_hand`. No policy change was made here; Maintainer/product policy sign-off is required if 0-bucket legacy products should instead display blank/unknown shop quantities.
- **Crash-consistency scope**: Interrupted rollback was tested via SQLite `RAISE(ABORT)` inside the migration transaction; power-loss / OS-level `SIGKILL` crash testing during WAL checkpointing was not simulated.
- **Production data diversity**: Disposable fixtures are synthetic representative records rather than an anonymized production RC2 dump.

Development checkpoint only. No release authorization.
