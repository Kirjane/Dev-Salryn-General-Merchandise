# POS MANUAL1-R2 Deep Repo Audit

## 1. Executive verdict

| Decision | Verdict |
|---|---|
| Proceed to I1 now | **No** |
| MANUAL1 repair required | **Yes** |
| Physical printer proof blocked | **Yes** |
| Backup UI required before the final package candidate | **Yes** |
| LIC-FINAL required before meaningful I1 completion | **Yes** |
| Recommended next branch | `KIRCH-POS-MANUAL1-FRONTEND-REPAIR` |

Branch: `KIRCH-POS-MANUAL1-R2-DEEP-REPO-AUDIT`  
Preferred base: `KIRCH-POS-MANUAL1-REPO-STUDY-FRONTEND-PRINTER-LICENSING-READINESS`  
Base SHA: `07af09cd1d7ceb2434ae0328ba70cab3420d1411`  
Canonical product SHA audited: `d7ade5b359a690a1d1d51a4d38aaef500d4d859d`

The R1 conclusions are substantially correct, but R2 found additional release-readiness concerns:

1. Manager has `StoreTerminal.View` in seeded permissions but is blocked from Host LAN Control by the frontend role allowlist. The policy is ambiguous and must be made intentional.
2. Cashier/operator screens contain milestone and engineering language such as `POS-M2`, `POS-M4`, `runtime proof`, and adapter class names. This is not commercial UI copy.
3. Store Settings can persist `WindowsPrinter` even though runtime composition cannot honor it. The copy warns about configuration, but the setting still represents an unavailable capability.
4. Several guard checks in S1/B1 automated coverage are source assertions rather than authenticated HTTP/session behavior tests. Core business behavior is tested, but endpoint authorization proof should be strengthened in the corresponding repair lanes.
5. Advanced official/reporting modules are permission-visible to Admin and Manager while remaining candidate/engineering surfaces. Their grouping and status language need stronger commercial separation.

MANUAL1 is required before package proof because Kirch could not complete receipt/reprint/void acceptance despite those features existing. Packaging the current interface would preserve a known acceptance blocker. PRINTER1, BACKUP-UI1, and LIC-FINAL remain separate lanes rather than being folded into frontend repair.

## 2. Evidence summary

### Branch and ancestry evidence

- `origin/KIRCH-POS-CANDIDATE-T1` resolved to `d7ade5b359a690a1d1d51a4d38aaef500d4d859d`.
- `origin/KIRCH-POS-MANUAL1-REPO-STUDY-FRONTEND-PRINTER-LICENSING-READINESS` resolved to `07af09cd1d7ceb2434ae0328ba70cab3420d1411`.
- R1 is exactly one commit ahead of the canonical candidate and adds only its report.
- R2 was created from the R1 report commit with a clean worktree.
- No production code, test, installer, licensing, or protected-ref change was made in R2.

### Commands and inspections

Executed repo-backed inspections included:

```powershell
git fetch origin
git rev-parse origin/KIRCH-POS-CANDIDATE-T1
git rev-parse origin/KIRCH-POS-MANUAL1-REPO-STUDY-FRONTEND-PRINTER-LICENSING-READINESS
git rev-parse origin/KIRCH-SANDBOX
git rev-parse origin/KIRCH-INSTALLER-M1
git rev-list --left-right --count d7ade5b...07af09c
git diff --name-status d7ade5b...07af09c
dotnet sln Salryn.sln list
rg --files
rg and Select-String across frontend pages, API clients, endpoint maps, permissions,
roles, printer adapters, backup services, licensing services, tests, and DevData
```

### Principal source areas inspected

- Frontend composition: `App.tsx`, `navigation.ts`, `security/permissions.ts`, `AppShell.tsx`
- Every host page in `src/Salryn.App.Web/src/pages`
- Every frontend API client in `src/Salryn.App.Web/src/api`
- Sales history, sale detail, receipt print, void, checkout completion, and inventory/product surfaces
- Default roles and permissions in `DefaultSeedData.cs`
- Store settings contracts, repository validation, endpoints, page, and S1 checks
- Receipt printer abstraction, service, endpoints, runtime composition, and M2 checks
- Controlled backup package service, restore foundation, endpoints, and B1 checks
- Local licensing contracts, file store, validator, install/status/entitlements endpoints, and M1-M3 checks
- Dashboard/owner report services, pages, and R1/T1 checks
- DevData reset/seed behavior and Users account-creation path
- Desktop commercial proposal HTML as product-context evidence

### Sanity gate results

- `dotnet build Salryn.sln`: **PASS**, 7 existing nullable warnings, 0 errors.
- `dotnet run --project tools\Salryn.Tools.CoreSmoke -- --only pos-t1-full-store-runtime-torture`: **PASS**.
- `npm --prefix src\Salryn.App.Web run build`: **PASS**.
- Vite repeated the known advisory for a 514.62 kB minified JavaScript chunk. This is non-blocking but remains a frontend quality item.
- `git diff --check`: run at final report boundary; result recorded in the handoff output.
- No manual UI, printer, scanner, backup restore, license, LAN, or installer proof was performed in R2.

## 3. Route and navigation map

The host console does not use independent URL routes for normal pages. It stores an `AppPage` key in React state. Only bootstrap and remote-client entry have URL/location-specific handling. Therefore “Route key” below means internal page key, not a bookmarkable URL.

| Page | Route key | Component | Nav visible? | Permission | Admin | Manager | Cashier | Auditor/read-only | Manual readiness |
|---|---|---|---|---|---|---|---|---|---|
| Dashboard | `dashboard` | `DashboardPage` | Yes, Manager | Authenticated plus non-Cashier role | Yes | Yes | No | No Auditor role | Usable; LAN content dominates |
| POS Checkout | `checkout` | `CheckoutPage` | Yes, Cashier | `Sales.Create` | Yes | Yes | Yes | No | Manually mostly proven |
| Sales History | `sales` | `SalesHistoryPage` | Yes, Cashier | `Sales.ViewHistory` | Yes | Yes | Yes | No | Implemented; manual discovery failed |
| Product Catalog | `products` | `ProductsPage` | Yes, Manager | `Products.View` | Yes | Yes | No by role allowlist | No | Manually proven; terminology gap |
| Stock Movements | `inventory` | `InventoryPage` | Yes, Manager | `Inventory.View` | Yes | Yes | No | No | Manually proven; workflow wording gap |
| Owner Reports | `owner-reports` | `OwnerReportsPage` | Yes, Manager | `Reports.View` | Yes | Yes | No | No | Functional; table-scroll refinement needed |
| Store Settings | `settings` | `StoreSettingsPage` | Yes, Admin | `Settings.Manage` | Yes | No by role allowlist | No | No | Major commercial UX gap |
| Users | `users` | `UsersPage` | Yes, Admin | `Users.Manage` | Yes | No | No | No | Creates Manager/Cashier only |
| Audit | `audit` | `AuditPage` | Yes, Admin | `Audit.View` | Yes | **No:** manager allowlist includes it but seeded permission does not | No | No | Policy mismatch is confusing but access fails closed |
| Host LAN Control | `host-lan-control` | `HostLanControlPage` | Yes, Advanced | Any terminal/deployment permission | Yes | **No:** Manager has `StoreTerminal.View` but role allowlist blocks page | No | No | Ambiguous policy; not a security bypass |
| Official Setup | `official-setup` | `OfficialSetupPage` | Yes, Advanced | `Settings.Manage` | Yes | No | No | No | Candidate/engineering boundary, not legal approval |
| Traditional Reporting | `traditional-reporting` | `TraditionalReportingPage` | Yes, Advanced | Any report/official reading/evidence permission | Yes | Yes | No | No | Explicit warnings exist; still visually product-visible |
| Production Reports | `production-reports` | `ProductionReportsPage` | Yes, Advanced | `Reports.View` or `OfficialReading.View` | Yes | Yes | No | No | Native PDF candidate surface, not approval |
| First-run setup | `/bootstrap` | `BootstrapSetupPage` | Not nav | First-run state + loopback controls | Fresh DB only | N/A | N/A | N/A | Manually proven earlier |
| Login | `/` unauthenticated | `LoginPage` | Not nav | Unauthenticated | Yes | Yes | Yes | No role exists | Functional |
| Remote client landing | Remote browser location | `RemoteClientLandingPage` | Not host nav | Remote-entry policy | N/A | N/A | N/A | Read-only mode exists separately | Requires LAN proof |
| Remote POS | Internal remote mode | `RemotePosClientPage` | Remote landing only | Pairing/trust/session | Role-dependent remote session | Manager/Cashier eligible by user copy | Eligible | N/A | Automated candidate; physical LAN proof separate |
| Remote read-only | Internal remote mode | `RemoteReadOnlyClientPage` | Remote landing only | Read-only remote controls | N/A | N/A | N/A | Not an Auditor role | Candidate surface |

### Route/navigation verdict

- Sales History is present, rendered, permissioned, and listed in navigation. It was not removed by SURFACE1.
- There is no URL route/deep link for host pages and no post-sale `View Sales & Receipts` action.
- Admin should see Sales History and Void. Kirch's failure is consistent with navigation/action discoverability, not absent backend capability.
- The Manager/Audit and Manager/Host-LAN combinations reveal two different role-permission mismatches. Both fail closed, but the policy needs to be made explicit and tested.
- Advanced reporting pages are reachable by privileged roles and need clearer separation from ordinary commercial workflows.

## 4. Kirch finding verification

| Finding | Confirmed? | Repo evidence | Severity | Required action | Branch |
|---|---|---|---|---|---|
| Checkout mostly works | Yes | Checkout has real shift, barcode, Fast Add, commit, receipt file, print-status, and new-sale paths; T1 exercises chained behavior | Not a defect | Preserve behavior; remove engineering copy | MANUAL1 |
| Fast Add product may lack SKU | Yes | Product SKU is nullable; Fast Add emphasizes barcode and minimum product creation | Minor | Decide later whether to generate a safe SKU or explain optional SKU | Separate narrow product-policy follow-up |
| Unit versus quantity is confusing | Yes | Catalog uses `Unit`, `Current stock`, and edit/stock actions in adjacent surfaces | Minor | Use `Unit of measure` and `Stock on hand`; explain edit does not alter stock | MANUAL1 |
| Product edit/stock actions need integration | Partly | Stock-In/Adjustment are already available from Product Catalog; context is not explained strongly | Minor | Improve selected-product context and ownership text; no backend merge | MANUAL1 |
| Inventory should Fast Add unknown receiving item | No, not as current Fast Add | Checkout Fast Add is a minimal cashier exception and lacks receiving/catalog decisions | Deferred | Design separate create-then-receive flow only if required | Later inventory lane |
| Sales History missing | Functionally no; experientially yes | Page, nav, client, endpoints, and permissions exist; no post-sale link/deep route | Blocker for manual acceptance | Rename/surface Sales & Receipts and add post-sale navigation | MANUAL1 |
| Receipt view/reprint unavailable | Functionally no; discoverability blocked | Sale detail exposes persisted snapshot and reprint; print service is non-destructive | Blocker for manual acceptance | Make receipt detail/reprint obvious after navigating to sales | MANUAL1 |
| Void unavailable | Functionally no; discoverability blocked | Void is inside completed sale detail, requires reason and `Sales.Void`; Admin/Manager have permission | Blocker for manual acceptance | Make guarded void action visible and explain eligibility | MANUAL1 |
| Owner summaries should appear on Dashboard | Partly | Four real cards already exist; void/backup/printer status absent | Minor | Add only source-backed operational statuses after contracts exist | MANUAL1 plus later UI integrations |
| Report boxes need bounded scrolling | Yes | Page has one bounded scroll region; individual large tables do not | Minor | Bound large data tables, keep summary cards stable | MANUAL1 |
| Store Settings underdeveloped | Yes | Single dense form, open currency text, no test print, no backup/license status grouping | Major | Rebuild information architecture without changing S1 semantics | MANUAL1 |
| Store logo missing | Yes, but no supporting contract | No logo model, path, endpoint, renderer, backup, or validation exists | Deferred/polish | Explicitly defer; do not add cosmetic upload shell | Later brand/receipt asset lane if required |
| Printer mode visible but not wired | Yes | Composition always constructs disabled adapter | Blocker for physical proof | Implement Windows adapter and composition in PRINTER1 | PRINTER1 |
| Only Admin account available | Yes by default | First run creates Admin; Users page can create Manager/Cashier; DevData has no role-user seed | Major for repeatable manual testing | Add dev-only role seed or documented manual setup | MANUAL1 |
| Auditor needs testing | Not currently possible | No Auditor role or permissions seed exists | Deferred feature decision | Do not fake it; separately define role if commercially required | Later role lane |

## 5. Additional issues found in R2

| Issue | Evidence | Severity | Required action | Branch |
|---|---|---|---|---|
| Engineering milestone copy is user-visible | Checkout/Sales pages mention POS-M2, POS-M4, runtime proof, adapter internals | Major commercial UX | Replace with operator language; keep diagnostics collapsed and neutral | MANUAL1 |
| Manager terminal permission is unusable in host nav | Manager has `StoreTerminal.View`, role allowlist excludes Host LAN Control | Major policy ambiguity | Decide read-only Manager LAN visibility or remove permission; add role tests | MANUAL1 |
| Manager Audit allowlist does not match permissions | Manager page allowlist includes Audit, but Manager lacks `Audit.View` | Minor policy drift | Align documented role matrix and source; keep fail-closed behavior | MANUAL1 |
| `WindowsPrinter` can be saved despite no adapter | Settings repository accepts mode; composition ignores it | Major / printer blocker | Disable unavailable choice or wire adapter in PRINTER1; avoid misleading success | MANUAL1 copy, PRINTER1 behavior |
| Store Settings error presentation uses raw string conversion | Page catches and renders `String(error)` rather than a refined field/error model | Minor | Map validation errors into readable per-section feedback | MANUAL1 |
| Backup endpoint permission proof is shallow | B1 service workflow is behavioral, but endpoint guard check is source-text assertion | Minor test-quality risk | Add authenticated API/session authorization proof in BACKUP-UI1 | BACKUP-UI1 |
| Settings endpoint permission proof is shallow | S1 behavior is real DB/receipt proof; guard assertion reads source text | Minor test-quality risk | Add authenticated API/session test while repairing Settings UI | MANUAL1 |
| Backup list verifies each package twice | `List()` calls `Verify(x!)` in both condition and projection | Minor efficiency/clarity | Refactor only in a dedicated B1 follow-up if material; not MANUAL1 | Deferred |
| Backup package contains DB only | Manifest has one `salryn.db`; S1 settings survive because stored in DB; external license/config are not included | Major documentation gap | State exact scope in UI; do not claim full machine backup | BACKUP-UI1 |
| License endpoints expose source/backup paths in contracts | Current license responses include controlled local paths | Minor security/UX review item | Prefer safe labels in UI; verify whether full paths need redaction | LIC-FINAL |
| Licensing runtime service is default-constructed | No configured signature verifier or machine fingerprint in API composition | Blocker for commercial licensing | Add production verifier/device policy | LIC-FINAL |
| LAN has no license entitlement/count | License features are broad and omit LAN terminal count | Blocker for commercial proposal | Add host/LAN terminal entitlements and visible locked state | LIC-FINAL |
| No license or backup status on Dashboard | No corresponding frontend clients/pages | Major readiness gap | Integrate only after LIC-FINAL/BACKUP-UI1 APIs are finalized | Later integration |
| Host pages are not bookmarkable | React state controls page selection | Minor | Add stable route/deep-link behavior narrowly or at least explicit navigation actions | MANUAL1 |
| Vite bundle exceeds advisory threshold | Current build emits a 514.62 kB chunk advisory | Minor/polish | Route-level lazy loading after functional repair; non-blocking now | Later frontend quality |
| Advanced official modules can look product-ready | Admin/Manager can see advanced reports; warnings exist but nav labels remain prominent | Major commercial boundary | Collapse/group as Advanced and preserve non-production language | MANUAL1 |

No raw QR command execution or structured barcode command path was found in Checkout. Barcode handling normalizes text and performs exact product lookup; unknown values require explicit Fast Add confirmation. Remote QR/discovery warnings are boundary copy, not a command parser.

## 6. Sales, receipt, reprint, and void path map

### Sales history and receipt path

| Layer | Repo path / behavior |
|---|---|
| Navigation | `sales` / `Sales History`, Cashier group |
| Permission | `Sales.ViewHistory`; seeded for Admin, Manager, Cashier |
| Frontend page | `SalesHistoryPage.tsx` |
| List client | `GET /api/sales/history` |
| Detail client | `GET /api/sales/{id}` |
| Receipt data | `SaleDetailResponse.receiptSnapshot`, sourced from persisted sale read model |
| Reprint client | `POST /api/receipts/{saleId}/print` |
| Reprint service | Reads existing sale once and sends persisted snapshot to adapter |
| Disabled/failure behavior | Returns explicit status; does not create/modify sale, payment, stock movement, or snapshot |
| Receipt file path | Checkout response can show created path; Sales History does not act as arbitrary filesystem browser |

Classification: **implemented and navigable in source, but insufficiently discoverable in the manual workflow**.

Exact MANUAL1 repair:

1. Change operator-facing label to `Sales & Receipts` while preserving route key and permissions.
2. Add `View Sales & Receipts` after checkout completion, separate from Print and New Sale.
3. Make list rows clearly open `Sale & Receipt Details` rather than generic `View`.
4. Keep receipt source as persisted snapshot. Do not regenerate from current product/settings data.
5. Explain unavailable reprint without exposing raw filesystem controls.

### Void path

| Layer | Repo path / behavior |
|---|---|
| Permission | `Sales.Void`; seeded for Admin and Manager, not Cashier |
| Frontend client | `saleVoid.ts` |
| Frontend action | Completed sale detail only; reason required; danger action |
| Endpoint | `POST /api/sales/{saleId}/void` |
| Backend behavior proof | M7 test proves reason required, stock reversal movement, preserved sale/payment/snapshot, and double-void rejection |
| Visibility gap | No indication in Sales list/nav that void lives inside completed sale detail; no explanation for operators lacking permission |

Classification: **implemented, permission-correct, behaviorally tested, but manually hidden behind a discoverability blocker**.

Exact MANUAL1 repair:

- Surface `Void available to authorized managers` in completed sale detail.
- Keep Cashier read-only and show no dangerous control.
- Add explicit confirm step in addition to required reason so accidental activation is harder.
- After void, refresh list/detail and show reversal count/status without suggesting the original sale was deleted.
- Include Inventory movement verification in manual acceptance.

## 7. Settings readiness map

| Area | Current contract/storage | Receipt/runtime effect | Validation | UX gap |
|---|---|---|---|---|
| Store name | SQLite `store_settings` | New receipt identity | Required | Buried in flat form |
| Business name | SQLite nullable | New receipt identity where renderer uses it | Repository normalization | No grouping/help |
| Address/contact/TIN | SQLite nullable | Receipt/store identity | Basic repository write | No commercial field guidance |
| Currency label | SQLite text | Display/receipt currency label | Non-empty only | Arbitrary text; inconsistent values possible |
| Receipt header/footer | SQLite nullable | New receipt snapshots only | Basic normalization | Needs preview/context |
| Receipt width | SQLite integer | Receipt formatting | Exactly 58 or 80 | Good constrained select |
| Printer mode | SQLite text | **No runtime adapter effect at current composition** | Disabled or WindowsPrinter | Misleading persisted capability |
| Logo | No model/storage | None | None | Must not be faked |

Recommended page structure:

1. **Configure Store**: store/business name, address, contact, TIN.
2. **Regional / Currency**: constrained supported currency, initially PHP unless broader support is intentionally tested.
3. **Receipt Appearance**: header, footer, width, text preview; explain historical immutability.
4. **Printer**: current effective adapter/status, selected printer later, test print later. Until PRINTER1, unavailable mode must be explicit.
5. **Backup**: link/status only after BACKUP-UI1.
6. **Licensing**: link/status only after LIC-FINAL.

Store Settings is **commercially underdeveloped**, not merely cosmetically rough. The persisted model is credible, but the current page does not guide installation/configuration and can save a printer mode the runtime cannot honor.

Logo classification: **deferred, not required before private beta**. A real implementation needs a controlled asset root, extension/MIME/size limits, safe decoding, receipt-rendering decision, backup inclusion policy, uninstall/reinstall preservation, and text-only fallback.

## 8. Product Catalog and Inventory readiness

- Edit Product correctly changes catalog identity/price/barcode/unit/tracking metadata; it must not directly alter stock.
- Stock-In and Adjustment correctly use inventory movement paths and are already reachable in Product Catalog and Inventory.
- The Catalog stock panel displays current stock and unit, but labels do not clearly separate `Unit of measure` from `Stock on hand`.
- Inventory search selects existing products. It intentionally does not create unknown products.
- Checkout Fast Add creates a minimal product from a confirmed unknown barcode. It is not a safe receiving workflow.

MANUAL1 repairs:

- Rename `Unit` to `Unit of measure`.
- Rename `Current stock`/`Stock` consistently to `Stock on hand`, followed by the unit.
- Add: `Product details do not change stock. Use Stock-In or Stock Adjustment.`
- Preserve selected product context when opening stock operations.
- Keep receiving Fast Add deferred. If later required, make it a create-product-first flow with SKU, unit, category, brand, cost, tracking, initial quantity, and receiving reason.

## 9. Dashboard and Owner Reports readiness

Current Dashboard metrics are real: Today Sales, Transactions, Products, and Low Stock. They are sourced from the dashboard API and should be retained.

Recommended low-risk changes:

- Add voided-today count only by extending/reusing the owner report read model; do not infer it in the browser.
- Demote the large LAN-host explanation and LAN management card below store operations.
- Add direct actions to Sales & Receipts, Stock Movements, and Owner Reports based on permissions.
- Do not display backup/printer/license success until their real effective-status APIs are available.

Owner Reports already constrains the overall page to viewport height and scrolls the whole content region. Large DataTable cards still grow inside that region. Apply bounded internal scrolling to Top Products, Cashier Totals, Category Totals, and Low Stock while keeping daily/weekly/monthly cards visible.

Classification: Dashboard hierarchy is **major commercial UX** because LAN dominates normal store operation; missing extra cards and internal table scroll are **minor**.

## 10. Printer architecture map

| Layer | Current truth |
|---|---|
| Contract | `IReceiptPrinterAdapter` with name, enabled state, and `PrintAsync` |
| Production adapter | Only `DisabledReceiptPrinterAdapter` is composed |
| Test adapter | `NoOpReceiptPrinterAdapter`, used by automated checks |
| Print service | Uses persisted receipt snapshot; catches failure; no POS mutation |
| Endpoints | Sale print/reprint plus test print |
| Permission | Sale create/history permissions, not Settings.Manage for test print |
| Store setting | `Disabled` or `WindowsPrinter` persisted |
| Composition | Ignores printer mode and always injects disabled adapter |
| Windows implementation | No Windows printer adapter class exists |
| Platform | Core/API are `net10.0`; WinForms/WebView are `net10.0-windows` |

Verdict: Windows printer support is **absent**, not merely unwired. The abstraction is ready, but no real adapter or printer selection exists.

PRINTER1 recommendation:

- Branch: `KIRCH-POS-PRINTER1-WINDOWS-PRINTER-WIRING`
- Add a Windows-targeted adapter around `System.Drawing.Printing.PrintDocument` or an equivalently bounded Windows print API.
- Keep Windows dependencies out of cross-platform Core contracts.
- Persist and validate an installed printer name/id.
- Enumerate printers through a guarded local endpoint; never accept arbitrary shell commands or driver paths.
- Resolve effective adapter from Store Settings at composition time.
- Move test print authorization to `Settings.Manage` or document why sales permission is intended.
- Add Store Settings effective printer status and Test Print.
- Prove normal Windows printer output, failed/offline printer behavior, page width/wrapping, repeat print, and no sale side effects manually.
- Defer ESC/POS, cutter, cash drawer, and device-specific thermal profiles.

Non-thermal Windows printers are technically feasible through the Windows print spooler, but physical compatibility and layout are manual claims requiring Kirch's real device proof.

## 11. Backup architecture map

| Capability | Current truth |
|---|---|
| Controlled root | `DbPaths.BackupPath` |
| Identifier | Opaque generated backup id |
| Package | Folder containing `salryn.db` plus `manifest.json` |
| Manifest | Created time, schema version, relative file path, size, SHA-256 |
| Validation | Traversal/rooted id rejection, containment, missing/tamper/schema checks |
| Restore | Explicit `RESTORE SALRYN BACKUP`, re-verification, safety backup, exclusive-open handling |
| API | Create/list/verify/restore under `/api/backups` |
| Permission | `Backup.Manage` |
| UI | None |
| Included data | SQLite DB only; S1 settings are included because they live in DB |
| External data | License and external config are not packaged; restore leaves them untouched |

BACKUP-UI1 is required before the final I1 package candidate because the commercial implementation includes backup-location orientation and the current capability is unreachable to a normal operator.

Minimum safe UI:

- Admin-only create, list, verify, and restore.
- Opaque id, created timestamp, size, schema/version, verification status.
- Explicit restore warning and confirmation phrase.
- Clear statement: package contains the Salryn database and DB-backed store settings; it is not a full Windows/user/license backup.
- No raw path input, raw JSON upload, arbitrary restore location, cloud destination, or automatic scheduling.

R2 test note: B1 behavior is real filesystem/SQLite proof. The endpoint permission assertion itself is source-level, so BACKUP-UI1 should add a real authenticated Cashier-denied/Admin-allowed API test.

## 12. Licensing architecture map

| Area | Current truth | Finalization gap |
|---|---|---|
| Status model | Unlicensed/Licensed/Expired/Invalid/Grace/Development | Define commercial permanent-license presentation |
| License document | Customer, edition, issue/expiry, machine binding, features, signature, schema | Add LAN terminal count and support/update metadata if adopted |
| Storage | `%LOCALAPPDATA%\Salryn\Licensing\license.json` | Decide machine/store-host ProgramData policy and migrate safely |
| Install | Controlled content import, temp/backup/replace, no caller path | Add operator UI and safe path redaction |
| Signature | Fail-closed if verifier absent | Configure embedded/public verifier; private key remains outside app/repo |
| Device binding | Validator option exists | No production fingerprint provider or replacement process |
| Entitlements | POS/RMO/Reports/Users/Backup/Licensing features | No `LAN.Host`, `LAN.Terminal` count, or read-only policy |
| Enforcement | Passive M3 service and helper | No intentional runtime/LAN gate rollout |
| Frontend | None | Status, import, effective entitlements, support/update display |
| Offline behavior | Local-only foundation | Must prove permanent use without Cloud |

I1 is package/install proof, not licensing. A disposable packaging spike could technically run before LIC-FINAL, but it must not be treated as the final I1 candidate because the package contents, persisted data contract, reinstall behavior, and LAN controls would still change.

Recommended LIC-FINAL branch: `KIRCH-LIC-FINAL-OFFLINE-LICENSE-LAN-ENTITLEMENTS`

Required scope:

1. Permanent offline host entitlement and edition contract.
2. Production public-key signature verification; no private key in repo/app.
3. Stable device binding and documented hardware replacement/reset process.
4. Controlled ProgramData license location for a machine/store host, or a documented reason to retain per-user storage; migrate existing LocalAppData license safely.
5. License Status and Import UI, including fail-closed reason and effective capabilities.
6. `LAN.Host`, operational terminal count, and policy for optional read-only terminal access.
7. Visible locked LAN state: status remains discoverable, while pairing/activation beyond entitlement is disabled with contact/configuration guidance.
8. Support/update period display separated from permanent runtime rights. Expired support must not disable purchased local operation.
9. Same-device app-folder deletion/reinstall and update preservation proof.
10. Intentional enforcement tests at host/LAN boundaries without Cloud dependency.

Manual/admin-only processes:

- Generating signed licenses with the protected private key.
- Approving device replacement/reset.
- Commercial entitlement issuance and customer identity reconciliation.

## 13. Role testing map

| Role | Exists? | Default user? | Key access | Manual setup path |
|---|---|---|---|---|
| Admin | Yes | Created during first run | All seeded permissions | Existing first-run account |
| Manager | Yes | No | Checkout, products, inventory, sales/void, reports; no Settings/Users; LAN host page blocked by role allowlist | Admin creates in Users |
| Cashier | Yes | No | Checkout, Sales History, shift; no void/reports/settings | Admin creates in Users |
| Auditor | No | No | None | Cannot be tested without new role feature |
| Remote read-only | A client mode, not a role | No | Restricted remote read models | Separate LAN pairing/configuration proof |

No DevData command seeds role users. Recommended MANUAL1 addition is a dev-only command such as `seed-role-test-users --confirm-dev-role-seed` that:

- refuses production/ProgramData paths;
- requires first-run completion;
- creates deterministic Manager and Cashier accounts only when absent;
- prints usernames but never commits passwords to source/report;
- supports safe replacement/reset only with explicit confirmation.

Alternatively, the manual checklist can require Admin to create both users through Users. Auditor should be deferred until its duties and permissions are explicitly approved.

Manual role matrix:

- Admin: all host pages; Settings, Users, Backup later, Void, advanced surfaces.
- Manager: checkout/catalog/inventory/sales/void/reports; verify Settings/Users are hidden. Resolve Host LAN policy first.
- Cashier: Checkout and Sales & Receipts only; verify no Void or management actions.
- Auditor: not testable and must not be claimed.

## 14. Commercial proposal alignment

The local commercial proposal was inspected as context. Its principal promises were compared with source:

| Commercial direction | Code readiness |
|---|---|
| Permanent offline one-store/one-host license | Architecture direction exists, production verifier/storage/device policy incomplete |
| Additional LAN terminal permanent add-on | LAN capability exists; license entitlement/count and locked state do not |
| Client-supplied hardware during software-only stage | Current disabled printer behavior is honest; real compatibility proof still required |
| Store identity configuration | Persisted and receipt-effective; UI needs commercial repair |
| License installation | Backend content install exists; production verification/UI absent |
| Backup-location orientation | Safe backend package exists; operator UI absent |
| Eligible support/updates without runtime subscription | Not represented in current license contract/UI |
| No automatic BIR/eSales/payment/hardware warranty claim | Current warnings generally preserve this boundary; Advanced pages still need visual separation |

The proposed base/LAN pricing model cannot be enforced honestly at the current SHA because local licensing has no LAN terminal entitlement count. The product should not be sold with that entitlement promise until LIC-FINAL is accepted.

## 15. Roadmap and branch acceptance criteria

### 1. `KIRCH-POS-MANUAL1-FRONTEND-REPAIR`

Scope:

- Sales & Receipts discovery, post-sale navigation, void/reprint action clarity.
- Configure Store grouping and validation/error UX.
- Product/Inventory terminology and stock-action context.
- Dashboard hierarchy and report table scrolling.
- Remove milestone/dev/runtime-proof copy from primary operator surfaces.
- Resolve Manager LAN/Audit role-policy mismatch.
- Add repeatable Manager/Cashier manual test setup or documentation.

Automated acceptance:

- Existing T1 and all targeted POS gates pass.
- Sales/receipt/void APIs unchanged unless a verified frontend contract defect requires a narrow correction.
- Role/page checks cover Admin, Manager, Cashier with real session permissions.
- Web build and diff hygiene pass.

Manual acceptance:

- Admin and Cashier can find Sales & Receipts.
- Receipt detail/reprint is discoverable.
- Admin/Manager can find Void; Cashier cannot.
- Settings, Dashboard, Product, Inventory, Reports, and role navigation click-through passes.

Forbidden claims: physical printer, backup UI, licensing final, installer, BIR/eSales/legal.

### 2. `KIRCH-POS-PRINTER1-WINDOWS-PRINTER-WIRING`

Automated acceptance:

- Windows adapter selection and validation.
- Disabled/offline/failure paths preserve sale state.
- Reprint uses persisted snapshot only.
- Settings.Manage guards printer configuration/test print.

Manual acceptance:

- Kirch selects an installed non-thermal Windows printer, test-prints, prints after sale, reprints, handles offline printer, and confirms no duplicate POS writes.

Forbidden claims: universal hardware compatibility, thermal ESC/POS, cutter, cash drawer, warranty.

### 3. `KIRCH-POS-BACKUP-UI1-CONTROLLED-BACKUP-SURFACE`

Automated acceptance:

- UI/API create/list/verify/restore by opaque id.
- Real Cashier denial and Admin allowance.
- Confirmation, tamper rejection, and restored DB readability.
- No raw path or JSON upload fields.

Manual acceptance:

- Create, verify, restore copied dev/test data; restart and inspect login/products/sales/settings.

Forbidden claims: full-machine backup, license backup, cloud backup, external-drive proof, clean-machine restore.

### 4. `KIRCH-LIC-FINAL-OFFLINE-LICENSE-LAN-ENTITLEMENTS`

Automated acceptance:

- Real public-key verification, fail-closed tamper behavior, storage migration, device binding, permanent rights, LAN count, UI import/status, offline enforcement, and reinstall-preservation tests.

Manual acceptance:

- Import test license, restart offline, verify host/LAN limits, replace/tamper test, same-device reinstall/update preservation.

Forbidden claims: Cloud licensing, payment sync, legal sufficiency, unrestricted hardware replacement.

### 5. `KIRCH-POS-I1-PACKAGE-INSTALL-PROOF`

Automated acceptance:

- Publish/package launches outside `dotnet run`, serves frontend, reaches local API, uses controlled paths, preserves accepted licensing/backup contracts.

Manual acceptance:

- Fresh test install, bootstrap/login, restart, upgrade preservation, printer/backup/license surfaces, and uninstall/reinstall policy on a test machine.

Forbidden claims: clean-machine/general installer proof until actually run, public release, production activation.

### 6. `KIRCH-POS-FINAL-MANUAL-QUALITY-REVIEW`

- Full role workflow, POS write/restart, reporting boundaries, backup/restore, license, printer, LAN include/defer decision, logs/console, and code review.

### 7. `KIRCH-BETA-PRIVATE-CANDIDATE`

- Documentation and private candidate only after maintainer acceptance of all included/deferred boundaries.

## 16. Final classification

### Blockers

- Sales/receipt/void manual discoverability.
- Physical Windows printer implementation/proof for any printer-included offer.
- LIC-FINAL for permanent offline/LAN commercial licensing.

### Major

- Store Settings commercial information architecture.
- Backup UI absence.
- Role-test repeatability and Manager LAN policy mismatch.
- Engineering copy in operator surfaces.
- Advanced reporting visibility/commercial boundary.
- Dashboard operational hierarchy.

### Minor

- Product unit/stock terminology.
- Product/stock action context.
- Owner report table scrolling.
- Manager Audit allowlist drift.
- Endpoint guard test depth for Settings/Backup.
- Host page deep-link/bookmark absence.
- Backup DB-only scope communication.
- Vite chunk advisory.

### Polish

- Store logo placeholder/branding treatment.
- Consistent operator labels and safe metadata presentation.

### Deferred

- Inventory receiving Fast Add.
- Auditor role.
- ESC/POS, cutter, cash drawer, device-specific profiles.
- Cloud backup, scheduling, external-drive UX.
- Hardware bundles and warranty.
- Support/update entitlement policy beyond LIC-FINAL display.

### Not defects

- Cashier cannot void or access management pages.
- Product edit does not change stock.
- Sales History does not accept arbitrary receipt filesystem paths.
- Backup is not raw JSON.
- Disabled printer does not roll back a committed sale.
- No product-image/media workflow exists.
- Official/reporting warnings do not constitute BIR/eSales approval.

## 17. Forbidden claims and final status

Still forbidden:

- Store-ready, beta-ready, or production-ready
- Physical printer or scanner proven
- ESC/POS/cutter/cash-drawer proven
- Installer or clean-machine install proven
- Production licensing complete
- Cloud licensing/payment sync implemented
- BIR/eSales/legal compliance or approval
- Customer-owned hardware warranty

Final status: `R2_STUDY_COMPLETE`

This branch is report-only. Future repair should normally branch from canonical `KIRCH-POS-CANDIDATE-T1` at `d7ade5b359a690a1d1d51a4d38aaef500d4d859d`, not from the audit branch, unless Kirch explicitly chooses otherwise.
