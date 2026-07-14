# POS MANUAL1 Repo Study: Frontend, Printer, Backup, and Licensing Readiness

## 1. Executive verdict

- Branch: `KIRCH-POS-MANUAL1-REPO-STUDY-FRONTEND-PRINTER-LICENSING-READINESS`
- Base: `KIRCH-POS-CANDIDATE-T1`
- Base SHA: `d7ade5b359a690a1d1d51a4d38aaef500d4d859d`
- Proceed to I1 now: **No.** The current package candidate would omit required manual-readiness repairs, a usable backup surface, and finalized licensing behavior.
- Repair required: **Yes.** A narrow MANUAL1 frontend repair should precede printer, backup UI, and licensing finalization.
- Printer blocked: **Yes for physical proof.** The print abstraction and endpoints exist, but runtime composition always supplies `DisabledReceiptPrinterAdapter`.
- Licensing before installer/package proof: **Yes.** LIC-FINAL is a separate prerequisite lane; I1 remains package/install proof, not licensing implementation.
- Backup UI status: **Missing.** The controlled B1 API/service exists, but no frontend page or navigation entry exposes it.
- Exact next branch: `KIRCH-POS-MANUAL1-FRONTEND-REPAIR`

This is an audit conclusion, not an implementation or acceptance claim.

## 2. Repo evidence

### Frontend navigation and permissions

Inspected:

- `src/Salryn.App.Web/src/App.tsx`
- `src/Salryn.App.Web/src/navigation.ts`
- `src/Salryn.App.Web/src/security/permissions.ts`
- `src/Salryn.App.Web/src/components/AppShell.tsx`

Evidence:

- Sales History still exists as page id `sales`, label `Sales History`, in the `Cashier` group.
- `App.tsx` renders `SalesHistoryPage` and passes `canVoid` from `Sales.Void`.
- Sales History requires `Sales.ViewHistory`.
- Admin has `Sales.ViewHistory` and `Sales.Void` in default seed data.
- Cashier has `Sales.ViewHistory` but not `Sales.Void`; this is expected separation.
- The shell presents all allowed pages in one left rail with compact group labels. There is no deep link from a completed checkout to Sales History and no dedicated receipt-history label.
- Page selection is in-memory application state rather than URL routing, so pages are not bookmarkable and reload returns to the first allowed/default page.

Conclusion: Sales History was not removed by SURFACE1 and is not permission-blocked for Admin. Kirch's finding is a discoverability/navigation defect.

### Sales, receipts, and void

Inspected:

- `src/Salryn.App.Web/src/pages/SalesHistoryPage.tsx`
- `src/Salryn.App.Web/src/api/sales.ts`
- `src/Salryn.App.Web/src/api/receiptPrint.ts`
- `src/Salryn.Api.Local/LocalSaleVoidEndpoints.cs`
- `src/Salryn.Api.Local/LocalReceiptPrinterEndpoints.cs`

Evidence:

- Sales History supports search, status/date filters, sale detail, persisted receipt snapshot display, and reprint.
- The sale detail includes `receiptSnapshot`; reprint uses the existing sale id and persisted snapshot path through the printer service.
- Void is intentionally located inside sale detail, appears only for a completed sale, and is additionally gated by `Sales.Void`.
- `POST /api/sales/{saleId}/void` exists and is guarded by `Sales.Void`.
- Print and reprint endpoints exist and are guarded by `Sales.Create` or `Sales.ViewHistory` as appropriate.
- The checkout result may expose a created receipt file path, but Sales History is a persisted snapshot/reprint surface, not a general filesystem receipt browser. It does not expose arbitrary paths.
- The test-print endpoint exists, but Store Settings has no test-print control.

Required repair:

- Rename or supplement navigation copy so receipts are discoverable, for example `Sales & Receipts` while preserving the route id and permission.
- Add a visible post-sale action to open Sales History without starting a new sale.
- Make the sale-detail actions visually explicit: `Reprint Receipt` and `Void Sale` in separate guarded action areas.
- Explain why void is unavailable when the operator lacks permission or the sale is not eligible.
- Do not create a raw receipt-path browser or regenerate historical receipts from mutable product data.

### Store Settings

Inspected:

- `src/Salryn.App.Web/src/pages/StoreSettingsPage.tsx`
- Store settings frontend API and local endpoints
- S1 receipt/settings contracts and automated checks

Evidence:

- Persisted fields include store/business identity, address/contact/TIN, currency label, receipt header/footer, receipt width, and printer mode.
- Settings read/write endpoints require `Settings.Manage`.
- New receipt snapshots consume current store settings; historical receipt snapshots remain immutable.
- Printer mode offers `Disabled` and `WindowsPrinter`, but selecting Windows printer does not wire a physical adapter.
- The page is one dense form rather than an understandable store-configuration workflow.
- Currency label is open text.
- No controlled store-logo contract, storage policy, upload endpoint, or receipt-rendering support exists.

Required repair:

- Reframe the page as `Configure Store` with sections: Store Profile, Receipt Appearance, Printer, and clear links/status for Backup and Licensing when those surfaces exist.
- Constrain currency to a small supported choice or validate the existing field; default to PHP for the current commercial context.
- State that product quantity is unaffected by settings and that printer mode does not prove hardware compatibility.
- Defer logo upload until there is a controlled asset root, type/size validation, receipt renderer policy, backup behavior, and uninstall/reinstall preservation contract. Logo absence should not block MANUAL1.

### Product Catalog and Inventory

Inspected:

- `src/Salryn.App.Web/src/pages/ProductsPage.tsx`
- `src/Salryn.App.Web/src/pages/InventoryPage.tsx`
- Product and inventory API wrappers

Evidence:

- Product Catalog supports create, edit, deactivate, Stock-In, Stock Adjustment, and product detail.
- Product edit owns catalog identity, barcode, pricing, unit, and tracking metadata; stock writes use separate inventory movement contracts.
- Product Catalog already exposes stock actions for the selected product, but the relationship between catalog fields, unit of measure, and stock quantity can be clearer.
- Inventory supports Stock-In and Adjustment and records movement-ledger entries. It searches existing products; it does not create products.
- Checkout Fast Add is a cashier exception for unknown barcodes. Reusing it for receiving would omit catalog and receiving decisions such as SKU, category, brand, cost, unit, tracking, and reason.

Required repair:

- Label `Unit` as `Unit of measure` and consistently label stock values as `Stock on hand` with the unit suffix.
- Add explanatory text in Edit Product that stock quantity is changed only through Stock-In/Adjustment.
- Preserve the selected product when moving between catalog detail and stock actions; avoid duplicate forms across pages.
- Keep Inventory Fast Add deferred. A receiving-oriented `Create product then receive stock` flow needs its own approved contract and should not reuse the cashier shortcut.
- Treat missing SKU on checkout Fast Add as a catalog-quality limitation. Barcode remains functional, but automatic SKU policy should be a separate narrow decision rather than invented in MANUAL1.

### Dashboard and Owner Reports

Inspected:

- `src/Salryn.App.Web/src/pages/DashboardPage.tsx`
- `src/Salryn.App.Web/src/pages/OwnerReportsPage.tsx`
- Owner report API/read models

Evidence:

- Dashboard already shows real Today Sales, Transactions, Products, and Low Stock values.
- It does not show voided transaction count, latest backup status, or printer readiness.
- LAN deployment guidance occupies disproportionate first-screen attention for a normal store operator.
- Owner Reports exposes active/voided totals, product/category/cashier summaries, low stock, and inventory value.
- Owner Reports has page-level scrolling, but large report tables do not each have bounded internal scrolling.

Required repair:

- Keep only real backend summaries. Add voided count only through the existing owner-report data; add backup/printer status only after those APIs are safely available to the dashboard.
- Move LAN deployment guidance out of the primary dashboard hierarchy.
- Give large report tables stable heights and internal scroll while keeping summary cards fixed and readable.
- Do not invent revenue, backup, printer, or compliance metrics.

### Roles and manual testability

Inspected:

- `src/Salryn.Infrastructure/Data/Initialization/DefaultSeedData.cs`
- `src/Salryn.App.Web/src/pages/UsersPage.tsx`
- frontend role/page rules and user endpoints
- `tools/Salryn.Tools.DevData`

Evidence:

- Defined roles are Admin, Manager, and Cashier. There is no Auditor role in the current role model.
- First run creates the Admin account only.
- Admin can create Manager and Cashier users through the Users page.
- DevData seeds the general-store product dataset but has no role-test-user command.
- Manager and Cashier navigation is determined by both role page allowlists and granted permissions.

Required repair/test preparation:

- Add a dev-only, explicit-confirmation role-user seed command or document deterministic Users-page setup for Manager and Cashier. It must target only `.salryn-dev` and must not ship fixed production credentials.
- Do not claim Auditor testing. If an Auditor role is commercially required, scope it as a separate role/permission feature with read-only acceptance tests.
- Add a concise role matrix to the manual proof checklist so hidden actions are distinguished from defects.

### Printer wiring truth

Inspected:

- receipt printer abstraction and adapters
- POS receipt print service
- local receipt printer endpoints
- API composition in `HostOperatorApiServices`
- store printer mode persistence
- project target frameworks

Evidence:

- The printer abstraction, disabled adapter, test adapter, print, reprint, and test-print service paths exist.
- Runtime API composition always injects `DisabledReceiptPrinterAdapter`.
- Persisting `WindowsPrinter` changes settings only; it does not select or instantiate a Windows printer adapter.
- `Salryn.Api.Local`, Core, Composition, and Infrastructure target `net10.0`; WinForms and Desktop WebView target `net10.0-windows`.
- Physical Windows printing must therefore be isolated behind the abstraction in a Windows-targeted implementation rather than coupling cross-platform Core/API contracts directly to Windows print APIs.

Recommended PRINTER1 scope:

- Add a Windows-targeted `IPosReceiptPrinter` adapter using Windows printing APIs such as `System.Drawing.Printing.PrintDocument`.
- Add a persisted printer identifier/name, guarded installed-printer enumeration, and deterministic validation.
- Resolve adapter selection from saved printer mode at composition time.
- Wire a Store Settings test-print action to the existing guarded endpoint.
- Render only the supplied receipt snapshot; reprint must remain sale/payment/stock side-effect free.
- Keep failures explicit and non-destructive; a committed sale remains committed.
- Prove ordinary Windows printer output manually with Kirch-provided compatible hardware.
- Defer ESC/POS protocol control, cutter, cash drawer, and device-specific width profiles until real hardware standards are selected.

### Licensing readiness

Inspected:

- M1/M2/M3 licensing contracts, file store, validator, enforcement service, and endpoints
- licensing frontend references
- local and remote licensing branch history

Evidence:

- The default license store is `%LOCALAPPDATA%\Salryn\Licensing\license.json`, with controlled temporary and backup files.
- This normally survives app-folder deletion/reinstall for the same Windows user, but it is per-user rather than machine-wide ProgramData state.
- Signed production licenses fail closed when no verifier is configured.
- Current API construction uses the default local license service and does not configure a production public-key verifier or machine fingerprint.
- M3 enforcement is passive. Existing checkout/LAN/runtime endpoints are not broadly gated by it.
- Features include broad names such as POS, Reports, Users, and Backup. There is no LAN terminal-count entitlement contract.
- No frontend license status/import/entitlements page exists.

Recommended LIC-FINAL scope:

- Decide and migrate to a documented machine-wide or per-user license location; for a store host, prefer a controlled ProgramData location with an explicit migration from LocalAppData and preserve-on-uninstall behavior.
- Configure a public-key signature verifier with no private key in the app or repo.
- Define a stable device-binding policy, hardware-replacement/support process, and permanent/no-expiry local-use semantics.
- Add guarded License Status and License Import UI using existing local endpoints.
- Define explicit offline entitlements for POS host use, LAN enablement, and allowed terminal count.
- Apply enforcement only at intentional capability boundaries and preserve offline startup; do not make normal operation depend on Cloud availability.
- Display support/update entitlement separately from permanent runtime rights.
- Prove license preservation across package update and same-machine reinstall before I1 completion.

I1 remains package/install proof after LIC-FINAL; it must not absorb licensing design.

### Backup UI and package truth

Inspected:

- controlled backup package service and local endpoints
- backup permission mapping
- frontend navigation/pages/API wrappers

Evidence:

- B1 exposes controlled create, list, verify, and restore operations under `/api/backups`.
- Endpoints require `Backup.Manage`.
- Backup identity is opaque and resolved under a controlled root.
- A package contains a manifest plus copied SQLite database, with relative paths, sizes, SHA-256 hashes, schema checks, tamper rejection, explicit restore confirmation, and safety-backup behavior.
- This is not a JSON export of database rows. Calling it an `upload backup JSON` flow would be inaccurate and unsafe.
- No Backup page, nav item, or frontend API client exists.

Recommended BACKUP-UI1 scope:

- Add a permission-gated Backup page for create, list, verify, and restore by opaque backup id.
- Show created time, package status, safe identifier, size, and verification outcome; do not expose or accept arbitrary paths.
- Require an explicit restore confirmation dialog and clearly explain rollback/safety backup behavior.
- Keep destination pickers, upload-by-path, cloud backup, scheduling, and external-drive claims out until separately designed and manually proven.

## 3. Kirch manual findings classification

| Finding | Classification | Repo-backed disposition |
|---|---|---|
| Sales History/receipts could not be found | Blocker | Implemented but insufficiently discoverable; MANUAL1 repair required. |
| Void flow could not be found | Blocker | Implemented inside sale detail and permission-gated; blocked by Sales History discovery and weak action visibility. |
| Physical printing unavailable | Blocker for printer proof | Expected at this SHA; runtime always uses disabled adapter. PRINTER1 required. |
| Store Settings vague/underdeveloped | Major | Contracts are sound; page needs commercial information architecture and clearer validation/status. |
| Role testing incomplete | Major | Only Admin is bootstrapped; Manager/Cashier can be created; Auditor does not exist. |
| Backup workflow not available in UI | Major | B1 backend is controlled and tested, but frontend surface is absent. |
| Product unit versus quantity confusion | Minor | Terminology and form guidance issue; stock write contracts are separate and correct. |
| Product edit and stock actions should feel integrated | Minor | Actions already coexist but need clearer ownership/context. |
| Inventory Fast Add for receiving | Not a defect / defer | Checkout Fast Add is not a safe receiving contract. |
| Owner summaries on Dashboard | Minor | Some real metrics already exist; void/backup/printer status require careful source-backed additions. |
| Owner report sections need internal scrolling | Minor | Page scroll exists; large tables need bounded local scroll. |
| Store logo missing | Polish / defer | No safe asset contract or receipt-rendering policy exists. |
| Fast Add product missing SKU | Minor product-policy gap | Barcode flow works; SKU policy is currently optional and should be separately decided. |

## 4. Additional issues found

### Blockers

- Licensing has no production verifier configuration, device binding, LAN terminal entitlement, enforcement rollout, or frontend UI. Final installer/beta work must not proceed before LIC-FINAL.

### Major

- Backup capability is invisible despite having a controlled backend API.
- Sales/receipt pages are internal-state pages rather than URL routes; no post-sale deep link or bookmarkable receipt history exists.
- Printer mode can be saved even though runtime composition cannot honor Windows printing, creating a misleading configuration state.
- No Auditor role exists despite manual-review language expecting one.

### Minor

- Dashboard gives LAN deployment guidance too much visual priority over daily store operations.
- Advanced traditional/production reporting surfaces remain visible to privileged operators and may be mistaken for approved production/legal output unless grouped and labeled carefully.
- Receipt file location is not available from Sales History; this is safer than raw path exposure, but operators need a clear persisted-snapshot/reprint explanation.
- The web build has a known large-chunk advisory. It is non-blocking for current local use but route-level lazy loading should be considered after functional closeout.

### Polish

- Use consistent operator language: `Sales & Receipts`, `Unit of measure`, `Stock on hand`, and `Configure Store`.
- Keep engineering/runtime diagnostics collapsed or below primary operator actions.

No evidence was found of a new product-image requirement, cloud dependency, live eSales submission, Crystal requirement, or BIR/legal approval.

## 5. Recommended repair sequence

1. `KIRCH-POS-MANUAL1-FRONTEND-REPAIR`
   - Sales/receipt and void discovery, post-sale navigation, Store Settings grouping/copy, Product/Inventory terminology, Dashboard priority, report table scrolling, and role-test documentation/helper.
   - No printer adapter, backup backend, licensing, installer, or legal behavior.
2. `KIRCH-POS-PRINTER1-WINDOWS-PRINTER-ADAPTER`
   - Windows adapter, printer selection, test print, safe failure handling, and Kirch physical proof. ESC/POS remains deferred.
3. `KIRCH-POS-BACKUP-UI1-CONTROLLED-PACKAGE-SURFACE`
   - UI/client for existing B1 create/list/verify/restore APIs using opaque ids only.
4. `KIRCH-LIC-FINAL-OFFLINE-LICENSE-ENTITLEMENT`
   - Production public-key verification, device binding, permanent offline rights, ProgramData/migration decision, license UI, LAN terminal entitlements, and preservation proof.
5. `KIRCH-POS-I1-PORTABLE-PACKAGE-INSTALL-PROOF`
   - Package/install/update proof only after the required UI and LIC-FINAL are included.
6. Final manual acceptance and code-quality review.
7. Private beta candidate only after maintainer acceptance.

## 6. Manual testing commands and safe paths

### Current development launch

```powershell
cd C:\Users\kirch\Salryn
npm --prefix src\Salryn.App.Web run build
dotnet run --project src\Salryn.Api.Local\Salryn.Api.Local.csproj --launch-profile "Salryn.Api.Local Development"
Start-Process http://127.0.0.1:5299
```

The API serves the built frontend; an npm dev server is not required for this proof path. Do not use this as physical printer proof because the runtime adapter is disabled.

### Safe dev data reset and seed

```powershell
dotnet run --project tools\Salryn.Tools.DevData -- reset-db --confirm-dev-reset
dotnet run --project tools\Salryn.Tools.DevData -- seed-general-store --count 1000 --confirm-dev-seed
```

These commands target the development root, including `.salryn-dev\data\salryn.db`, and must not be redirected to production ProgramData.

### Role users

No repo-backed role-seed command exists. Log in as the bootstrapped Admin and use Users to create Manager and Cashier test users. No Auditor role is currently available. Record local test credentials outside source control and do not reuse production credentials.

### Known safe development paths

- Database: `.salryn-dev\data\salryn.db`
- Development config, receipts, backups, reports, and logs: controlled subdirectories under `.salryn-dev`
- Production paths use controlled ProgramData/LocalAppData policies and must not be used for destructive manual tests.

Stop the API with `Ctrl+C` in its terminal. No separate frontend server cleanup is required for the production-dist launch path.

## 7. Claims still forbidden

- Store-ready
- Beta-ready
- Production-ready
- Physical printer proven
- Physical scanner proven
- ESC/POS, cutter, or cash-drawer proven
- Installer or clean-machine install proven
- Production licensing complete
- Cloud licensing implemented
- BIR/eSales/legal compliance or approval
- Customer-owned hardware warranty or compatibility beyond separately tested equipment

## 8. Final status

`STUDY_COMPLETE`

The automated T1 candidate remains the evidence base. This study neither changes product behavior nor promotes any branch. Manual repairs, physical printer proof, backup UI, licensing finalization, package/install proof, and final acceptance remain separate future lanes.
