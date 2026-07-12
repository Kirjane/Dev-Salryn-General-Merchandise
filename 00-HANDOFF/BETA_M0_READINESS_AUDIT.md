# BETA-M0 — Readiness Audit

## Branch / base

Branch: `KIRCH-BETA-M0-READINESS-AUDIT`

Base branch: `KIRCH-FRONTEND-WIRING-UX-M2`

Base SHA supplied by Kirch: `b315554cdc7f5ce6a879c877a357610eca20c2ec`

Protected refs supplied by Kirch and not intentionally touched:

- `KIRCH-SANDBOX = 1f74cd8bcaca1a5df487aa61677ee9829dd7fedb`
- `KIRCH-INSTALLER-M1 = 6b9c46676390b8a86a989eca600cb02e406ce865`

## Scope

Report-only audit.

This lane does not implement installer changes, package changes, database changes, license changes, backend changes, frontend changes, seed changes, RMO/BIR/eSales changes, product media, or branch promotion.

This report is connector-authored. Local `rg`, `dotnet`, `npm`, installer, installed-app launch, and manual runtime proofs were not run by this chat.

## Audit evidence summary

### Existing deployment planning

The historical deployment lock says the project was originally at planning-lock level with "No installer yet" and defines the intended one-Windows-PC / one-local-SQLite model. It also defines the intended production data root under `C:\ProgramData\Salryn` with `data`, `backups`, `exports`, `logs`, `receipts`, and `config` folders.

The same deployment lock states future installer goals: install the app, create ProgramData folders, create a desktop shortcut, install runtime if needed, preserve existing database during update, and never delete client data during update.

### Current production data paths

Current runtime code has a production composition path and validates production writability before creating the composition. Production data root is `Environment.SpecialFolder.CommonApplicationData/Salryn`, while development data root is `<repo>/.salryn-dev`.

Current `DbPaths` creates the following controlled folders:

- `data`
- `backups`
- `exports`
- `logs`
- `receipts`
- `config`

The production DB path is `data/salryn.db` under that root.

### Startup / static frontend

The local API is an ASP.NET Core app targeting `net10.0`. Runtime startup creates the local composition, initializes the database when configured, wires the session store and services, maps API endpoints, and serves the built web frontend from `src/Salryn.App.Web/dist` when `index.html` exists.

The web frontend is Vite/React and its build script is `tsc -b && vite build && node scripts/write-build-stamp.mjs`.

M0 risk: static dist resolution currently searches repository roots from `AppContext.BaseDirectory` and current directory. This is acceptable for repo/dev proof, but beta installed proof must demonstrate that packaged app static assets resolve outside a repo checkout.

### Database initialization and migration behavior

Database initialization runs pending migrations, seeds default data, then checks first-run status. Missing DB reports first-run required and pending migrations equal configured migration count. Existing DB reports pending migrations and first-run status.

M0 risk: installer/upgrade proof must show migrations run safely against an existing installed DB and that failed migration behavior does not leave a partially upgraded launch path.

### First-run/bootstrap/dev seed truth

Current accepted upstream frontend base includes the previously accepted first-run/bootstrap/dev-seed stack. For beta, first-run must still be proven from installed-app data path, not only `.salryn-dev` or `dotnet run`.

### License behavior

Local license endpoints exist:

- `GET /api/license/status`
- `GET /api/license/entitlements`
- `POST /api/license/install`

Status and entitlements require authenticated local access. Install requires `Settings.Manage` permission. License install accepts license document content, rejects unsupported fields, rejects caller path fields, validates before write, writes canonical JSON, and revalidates after write.

The license file store defaults to `%LOCALAPPDATA%/Salryn/Licensing/license.json`, validates file names against rooted paths and traversal, and creates a backup file when replacing an existing license.

M0 risk: beta installer/upgrade proof must decide whether license storage under LocalApplicationData is acceptable when app data lives under ProgramData, and must prove installed-app license status and replacement behavior.

### Backup / restore behavior

Deployment planning defines backup requirements, but current audited repo-visible frontend navigation still keeps Backup disabled because no approved backup API contract exists for the React shell. `DbPaths` creates a backup folder, but this audit did not verify an installed-app backup/restore command or UI.

M0 blocker: beta cannot claim safe upgrade without a manual backup path or an implemented backup-before-upgrade path.

### Reports / export behavior

Traditional Reporting page explicitly says host-only X/Z/EJ/eSales draft, activation OFF, and no BIR submission. Production Reports page says native PDF is primary and Crystal/printer integration is parked. It also explicitly states no Crystal Reports, SAP runtime, printer integration, arbitrary output paths, cloud upload, BIR approval, eSales production transmission, or legal production submission.

M0 decision needed: M4 must either include one installed native PDF/export proof or explicitly defer report export from beta proof.

### Frontend accepted branch state

Frontend navigation enables Dashboard, Checkout, Products, Inventory, Sales History, Users, Audit, Host LAN Control, Official Setup, Traditional Reporting, and Production Reports. Official Output Text File, Settings, and Backup remain disabled with reasons because the React shell has no approved API contracts for those surfaces.

Permissions map Dashboard as authenticated-only; Checkout requires `Sales.Create`; Products requires `Products.View`; Inventory requires `Inventory.View`; Sales History requires `Sales.ViewHistory`; Users requires `Users.Manage`; Audit requires `Audit.View`; Official Setup requires `Settings.Manage`; Traditional Reporting requires `Reports.View` / `OfficialReading.View` / `OfficialEvidence.Export`; Production Reports requires `Reports.View` / `OfficialReading.View`.

## Beta blockers

1. Installer/package/startup proof is not established in this M0 connector session.
2. Existing deployment planning historically says no installer yet; M1 must inspect current installer assets locally and either prove package/startup or stop BLOCKED.
3. Installed app static frontend resolution is unproven outside repo-root layout.
4. Fresh install first-run proof is not proven from installed production data path.
5. Upgrade preserving DB/license/config is not proven.
6. Backup-before-upgrade or manual backup path is not proven.
7. Installed-app license status/import/restart proof is not proven.
8. Installed-app checkout write/restart persistence proof is not proven.
9. Reports/export beta inclusion decision is unresolved.
10. LAN beta inclusion decision is unresolved.
11. No local gates were run in this connector session.

## Hard non-deferrables before private beta freeze candidate

- Package or installable app startup proof.
- Fresh install first-run proof from installed app.
- Upgrade preserves DB, license, and config.
- License behavior proof from installed app.
- Backup/rollback path before upgrade.
- Checkout write then restart proof from installed app.
- Report/export proof if visible in beta, or explicit M4 deferral.
- LAN proof if included in beta, or explicit M4 deferral.

## Safe deferrals

- BIR/eSales legal approval.
- Live eSales submission.
- Crystal runtime.
- Printer integration.
- Cloud upload.
- Settings UI.
- Backup UI.
- Product create/edit/import/deactivate.
- Inventory adjustment/receiving.
- User edit/deactivate/reset.
- Public release.
- Production activation.
- Official branch promotion.
- Product images/media.

## Current risks

- Package topology risk: current static-web resolution must be verified in installed layout.
- Data location split risk: DB/config/export/log roots use ProgramData while local license defaults to LocalAppData.
- Backup risk: backup folder exists by path, but backup workflow proof is not established.
- Upgrade risk: migrations exist but upgrade rollback behavior has not been installed-app proven.
- Report risk: report surfaces are visible and need include/defer decision.
- LAN risk: Host LAN Control is visible and needs include/defer decision.
- Legal wording risk: reporting and official setup surfaces must retain non-production boundaries.

## Next implementation/proof lanes

### BETA-M1 — Installer / Package / Startup Proof

Required next decision:

- If installer/package scripts exist and are safe, run packaging and installed-app startup proof.
- If not, stop with BLOCKED and report missing package path.

Must prove installed app starts without `dotnet run`, static frontend loads, first-run setup works, login works, restart works, logs/data/config/license paths are known.

### BETA-M2 — Upgrade / Data / License Preservation

Must use test data only. Must capture DB/license/config paths and prove upgrade preserves state. Must document backup/rollback path.

### BETA-M3 — Installed Runtime HARD Proof

Must run from installed app, not repo `dotnet run`. Checkout write/restart proof is non-deferrable.

### BETA-M4 — Reports + LAN Include/Defer Decision

Reports: prove native export from installed app or explicitly defer. LAN: prove real LAN device/client or explicitly defer to single-device beta.

### BETA-M5 — Private Beta Freeze Candidate Notes

Only after M1-M4 either pass or explicitly block/defer where allowed.

## Manual beta proof checklist

- Install/package app to test location.
- Launch installed app without `dotnet run`.
- Confirm static frontend loads.
- Confirm production data path.
- Confirm logs path.
- Confirm config path.
- Confirm license path.
- Fresh data first-run setup.
- Admin login.
- Restart and login again.
- Product Catalog loads/search/filter/detail.
- Inventory loads/filters/movements.
- Checkout open shift, add products, insufficient cash refusal, sufficient cash sale, new sale.
- Restart after sale and verify products/sales/inventory persist.
- License missing/valid/invalid behavior if test material exists.
- Backup/rollback path captured.
- Reports include/defer proof.
- LAN include/defer proof.
- No product images/media.
- No BIR/eSales/legal/production claims.

## Gates

Not run by this connector session.

Required local gates before M1:

```powershell
cd C:\Users\kirch\Salryn
git checkout KIRCH-BETA-M0-READINESS-AUDIT

dotnet build Salryn.sln
dotnet run --project tools/Salryn.Tools.CoreSmoke
npm --prefix src/Salryn.App.Web run build
git diff --check
git status
```

## Non-claims

This M0 audit does not claim:

- independent Sol verification
- Kirch acceptance
- local build pass
- CoreSmoke pass
- npm build pass
- installed app proof
- package proof
- upgrade proof
- license installed-app proof
- backup proof
- report export proof
- LAN proof
- private beta readiness
- public release readiness
- production readiness
- BIR/eSales/legal approval
- branch promotion

## Status

`CANDIDATE_PENDING_VERIFICATION`

M1 is not started from this connector session because M0 gates and package/startup proof require local execution.