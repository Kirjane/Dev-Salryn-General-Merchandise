# GM-R1 Integrated-Host, Valuation, and Windows Qualification

Mode: L1_SUPERVISED

Branch: `kurt/gm-r1-inventory-reporting-ux`
PR: #13 (Draft)
Base (`feat/gm-rc2-uom`): `79c12f6f2a81be25b8cd02a686ab7426bc7c5bfb`

## 1. Authenticated Integrated-Host HTTP Qualification (`Salryn.IntegratedHostChecks`)

Executed against a live `Salryn.Api.Local` ASP.NET Core `WebApplication` bound to an ephemeral loopback port (`http://127.0.0.1:0`) with isolated disposable SQLite storage and real `LocalApiSessionService` cookie authentication (`salryn.sid`):

- **Command**: `dotnet run --project tests/Salryn.IntegratedHostChecks`
- **Exit Code**: `0`
- **Result**: **47/47 PASS**
- **Coverage**:
  - **Auth & RBAC (11/11 PASS)**: Anonymous `401 Unauthorized` on `/api/inventory/locations`, `/api/inventory/stock-in`, `/api/inventory/transfer`, `/api/products/fast-add`, `/api/production-reports/dataset`, `/api/owner-analytics/payment-mix`; limited-permission `403 Forbidden` on write/report endpoints.
  - **GM-01 over HTTP (9/9 PASS)**: `GET /api/inventory/locations` (`MAIN-STORE`, `WAREHOUSE`), `POST /api/products/fast-add` (50 units to `WAREHOUSE`), `POST /api/inventory/stock-in` (10 units to `MAIN-STORE`), `POST /api/inventory/transfer` (20 units `WAREHOUSE -> MAIN-STORE`), and persisted SQLite verification (`stock_on_hand=60`, `MAIN-STORE=30`, `WAREHOUSE=30`, `stock_transfers=1`).
  - **GM-02 over HTTP (15/15 PASS)**: Filtered `POST /api/production-reports/dataset` (`inventory-on-hand`), 64-char `datasetSha256` preview hash, `POST /api/production-reports/export/csv` (`200 OK`, `text/csv`, `attachment`, filtered barcode), `POST /api/production-reports/export/pdf` (`200 OK`, `application/pdf`, `attachment`, valid `%PDF-` header), and cross-session preview isolation (`409 Conflict` when a second Admin session attempts to export the first session's cached preview hash).
  - **GM-03 over HTTP (12/12 PASS)**: `GET /api/owner-analytics/payment-mix` (voided sale excluded), `GET /api/owner-analytics/export/sales.csv` (`200 OK`, `text/csv`, completed Cash/GCash/Credit receipts + voided audit row), `?paymentMethod=GCash` (excludes voided receipt), and `?paymentMethod=AccountsReceivable` (isolates credit/AR receipt).
  - **Failure-Safe Cleanup**: Disposable temp directory removed in `finally` after `app.StopAsync()` and `SqliteConnection.ClearAllPools()`.

## 2. Inventory Valuation Scope Assessment

- **Finding**: `PreCrystalReportDatasetService.Inventory.cs` explicitly declares `"Valuation is not included."` in `boundaryNote` and `summary`, and `InventoryOnHand` is intentionally scoped as an operational quantity snapshot (without aggregating incompatible units).
- **Preservation**: Product `cost_price_cents` and `selling_price_cents` are preserved across migration v34 (verified in `Salryn.Rc2UpgradeChecks`, 315/315 PASS).
- **Recommendation**: Do **not** expand GM-R1 scope with a new valuation report unless Engineer Kirch explicitly directs it.

## 3. Windows WebView2 & Physical Printing Qualification (Environment Blocker)

- **Environment Blocker**: Current qualification host is Linux (`linux`); no Windows host or WebView2 runtime is available in this environment.
- **Unverified Cases**:
  1. Native Windows WebView2 CSV download trigger, filename preservation (`inventory-on-hand-*.csv`, `salryn-sales.csv`), and destination handling in `Salryn.App.WinForms`.
  2. Native Windows WebView2 PDF download trigger, filename preservation (`inventory-on-hand-*.pdf`), and viewer/save dialog behavior.
  3. Physical printer output and page-fit verification for compact native PDF inventory reports.
- **Reproducible Manual Qualification Procedure (Windows Host)**:
  1. Launch `Salryn.App.WinForms` against a disposable dev database.
  2. Sign in as Admin, navigate to **Production Reports -> Inventory on Hand**, apply a product search filter, and click **Preview**.
  3. Click **Download CSV** and **Download PDF**; verify both files save cleanly via WebView2 with expected filenames and open without corruption.
  4. Print the downloaded PDF to a physical printer and confirm table readability and non-truncated columns.
  5. Navigate to **Owner Reports**, click **Export Sales CSV**, and verify WebView2 download completion.

## 4. Full Backend Regression Matrix

| Suite | Command | Exit Code | Result |
|---|---|---|---|
| Integrated-Host HTTP | `dotnet run --project tests/Salryn.IntegratedHostChecks` | `0` | **47/47 PASS** |
| RC2 Upgrade & Recovery | `dotnet run --project tests/Salryn.Rc2UpgradeChecks` | `0` | **315/315 PASS** |
| Inventory & Reporting | `dotnet run --project tests/Salryn.InventoryLocationChecks` | `0` | **444/444 PASS** |
| Procurement & Receiving | `dotnet run --project tests/Salryn.ProcurementChecks` | `0` | **PASS** (LPI runtime + **35/35** warehouse receiving) |
| Payment Reporting | `dotnet run --project tests/Salryn.PaymentReportingChecks` | `0` | **39/39 PASS** |

Development checkpoint only. No independent acceptance or release authorization.
