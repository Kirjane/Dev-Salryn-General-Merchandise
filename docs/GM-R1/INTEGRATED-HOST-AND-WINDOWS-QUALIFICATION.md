# GM-R1 Integrated-Host, Valuation, and Windows Qualification

Mode: L1_SUPERVISED

Branch: `kurt/gm-r1-inventory-reporting-ux`
PR: #13 (Draft)
Base (`feat/gm-rc2-uom`): `79c12f6f2a81be25b8cd02a686ab7426bc7c5bfb`

## 1. Authenticated Integrated-Host HTTP Qualification (`Salryn.IntegratedHostChecks`)

Executed against a live `Salryn.Api.Local` ASP.NET Core `WebApplication` bound to an ephemeral loopback port (`http://127.0.0.1:0`) with isolated disposable SQLite storage and real `LocalApiSessionService` cookie authentication (`salryn.sid`):

- **Command**: `dotnet run --project tests/Salryn.IntegratedHostChecks`
- **Exit Code**: `0`
- **Result**: **112/112 PASS**
- **Coverage**:
  - **Real `/api/auth/login` & RBAC**: Bootstrapped Admin login (`401` on bad password, `200` + `salryn.sid` cookie on valid password), exact seeded `AdminRoleId` permissions (no union-of-permissions shortcut), `401` anonymous and `403` limited-user enforcement across GM-01, GM-02, GM-03, checkout, and void routes.
  - **GM-01 over HTTP**: `GET /api/inventory/locations`, `POST /api/products/fast-add`, `POST /api/inventory/stock-in`, `POST /api/inventory/transfer`, `POST /api/shift/open`, `POST /api/checkout` (over-shop rejection when shop=30 / warehouse=30, valid 5-unit shop deduction), and `POST /api/sales/{id}/void` (restoring 5 units to original `MAIN-STORE` location).
  - **GM-02 over HTTP (all 3 report kinds)**: `inventory-on-hand`, `stock-movement`, and `low-stock-reorder` filtered preview, CSV & PDF downloads (`X-Salryn-Dataset-Sha256` match, `PdfReader.Open` structural + non-empty page content + metadata `Subject` verification), and strict `409 Conflict` (`Reports.PreviewUnavailable`) cross-session preview isolation without data disclosure.
  - **GM-03 over HTTP**: Parsed `GET /api/owner-analytics/payment-mix` JSON asserting exact per-method totals (Cash=15000, GCash=25000, Maya=0, Debit=0, Utang=30000, Total=70000 cents, excluding voided sales), plus `sales.csv` unfiltered, `?paymentMethod=GCash`, and `?paymentMethod=AccountsReceivable` exports.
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
| Integrated-Host HTTP | `dotnet run --project tests/Salryn.IntegratedHostChecks` | `0` | **112/112 PASS** |
| RC2 Upgrade & Recovery | `dotnet run --project tests/Salryn.Rc2UpgradeChecks` | `0` | **315/315 PASS** |
| Inventory & Reporting | `dotnet run --project tests/Salryn.InventoryLocationChecks` | `0` | **444/444 PASS** |
| Procurement & Receiving | `dotnet run --project tests/Salryn.ProcurementChecks` | `0` | **PASS** (LPI runtime + **35/35** warehouse receiving) |
| Payment Reporting | `dotnet run --project tests/Salryn.PaymentReportingChecks` | `0` | **39/39 PASS** |

Development checkpoint only. No independent acceptance or release authorization.
