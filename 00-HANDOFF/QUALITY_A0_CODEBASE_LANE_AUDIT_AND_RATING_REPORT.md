# QUALITY A0 — Codebase Lane Audit And Rating Report

## 1. Executive Summary

This is a repo-grounded quality audit before any separate Salryn Cloud M0 work begins. It is not a milestone promotion and does not implement fixes.

Overall assessment: Salryn is substantially past prototype. The codebase has clear local-first architecture, a meaningful local API/WebView host, a mature LAN/remote POS boundary, a large RMO/reporting engineering candidate surface, and local licensing M1/M2/M3 boundaries. The strongest evidence is architectural separation and extensive smoke coverage. The weakest evidence is runtime confidence: many gates are source-string, compile, or in-memory smoke checks rather than live end-to-end workflow proof.

Cloud M0 recommendation: delay Cloud implementation. A separate Cloud M0 architecture-only study can proceed after this audit if it remains read-only/design-only, but implementation should wait until local runtime proof and release packaging evidence are stronger.

Top blockers before any cloud implementation:

1. Current health gates requested by Kirch were not locally run by this audit session.
2. CoreSmoke is large and useful, but many checks are source assertions or synthetic harnesses, not live operator workflows.
3. Licensing M2/M3 have good service boundaries but runtime endpoint workflows remain the major proof gap.
4. Installer/release packaging is not proven from this branch.
5. RMO/BIR/eSales remains engineering-candidate/local-only; legal and external compliance remain unclaimed.
6. Reporting export is controlled and native-PDF oriented, but printer/UI/operator export workflow evidence remains limited.
7. Frontend appears capable but still needs workflow proof across real pages, stale bundle handling, and operator acceptance.
8. Runtime DB migration/writability and backup/recovery need repeated real-machine proof for release readiness.
9. Remote POS has strong boundary design, but multi-terminal durability and recovery remain higher-risk runtime surfaces.
10. Cloud contracts must not couple local operation to internet or payment state.

## 2. Current Repo Truth

Review target requested by Kirch:

- Base branch: `KIRCH-LICENSING-M3-LOCAL-ENFORCEMENT-BOUNDARIES`
- Accepted SHA: `0c805899f5a83135ec3be582edf3dcb3359263cc`
- M3 compare truth checked by connector: `0c805899f5a83135ec3be582edf3dcb3359263cc` is 13 ahead / 0 behind versus M2 base `657b3d830567771c2d53b35ab1c9ca5d25cfcfde`.
- After one accidental connector write to the accepted M3 branch, M3 was restored by force-ref to `0c805899f5a83135ec3be582edf3dcb3359263cc`; connector compare then showed accepted M3 branch identical to that SHA before the audit report branch write.
- Audit branch created: `KIRCH-QUALITY-A0-CODEBASE-LANE-AUDIT`
- Report path: `00-HANDOFF/QUALITY_A0_CODEBASE_LANE_AUDIT_AND_RATING_REPORT.md`

Protected ref expectations supplied by Kirch:

- `KIRCH-SANDBOX = 1f74cd8bcaca1a5df487aa61677ee9829dd7fedb`
- `KIRCH-INSTALLER-M1 = 6b9c46676390b8a86a989eca600cb02e406ce865`

Local required commands were not run by this ChatGPT connector session because it cannot execute PowerShell in `C:\Users\kirch\Salryn`:

```powershell
cd C:\Users\kirch\Salryn
git fetch origin
git checkout KIRCH-LICENSING-M3-LOCAL-ENFORCEMENT-BOUNDARIES
git status
git rev-parse HEAD
git rev-list --left-right --count 657b3d830567771c2d53b35ab1c9ca5d25cfcfde...HEAD
git rev-parse origin/KIRCH-SANDBOX
git rev-parse origin/KIRCH-INSTALLER-M1
```

Requested health gates were not run locally:

```powershell
dotnet restore Salryn.sln
dotnet build Salryn.sln
dotnet run --project tools/Salryn.Tools.CoreSmoke -- --only licensing-m1-local-license-foundation
dotnet run --project tools/Salryn.Tools.CoreSmoke -- --only licensing-m2-signed-license-install-import
dotnet run --project tools/Salryn.Tools.CoreSmoke -- --only licensing-m3-local-enforcement-boundaries
dotnet run --project tools/Salryn.Tools.CoreSmoke
npm --prefix src/Salryn.App.Web run build
```

Evidence class separation:

| Evidence class | Available in this audit | Rating |
| --- | --- | --- |
| Remote repo truth | Yes, through GitHub connector file/commit/compare operations | Usable |
| Local build/test/smoke evidence | Not run in this audit | Missing |
| Source-level structure evidence | Yes, through targeted file inspection | Strong |
| Runtime/manual acceptance evidence | Present in prior LAN handoff docs; not independently rerun | Useful but stale/secondary |
| External/legal/compliance evidence | Not present; explicitly unclaimed | Missing |
| Unverified claims | Kept separate from ratings | High-risk until rerun |

## 3. Overall Architecture Review

### Strengths

- Solution has separated C# projects for core domain, infrastructure, local API, local composition, host/app, desktop WebView, tools, and tests.
- `Salryn.Core` has no package references and targets `net10.0`, keeping the domain/contracts layer light.
- `Salryn.Infrastructure` references `Salryn.Core` and owns SQLite/PDF dependencies, preserving a clear dependency direction.
- `Salryn.Api.Local` references local composition, core, host, and infrastructure; it is the local endpoint and static-host boundary.
- `SalrynLocalComposition` acts as a clear composition root for database initialization, repositories, authentication, and read repositories.
- Local-first paths use controlled app data roots for database, exports, logs, receipts, config, licensing, and native PDF report artifacts.

### Weaknesses

- The API application factory is a large route-registration hub. It is understandable but becoming dense.
- CoreSmoke has become a very large omnibus test runner; this is useful for regression coverage but makes quality confidence hard to interpret without categorizing what each check actually executes.
- Several lanes are documented as candidate/freeze/state boundaries rather than fully productized operator workflows.
- External compliance and release proof remain outside the repository.

Maintainability rating: **4/5**. Architecture is coherent, but the test and route-registration scale is becoming a maintenance risk.

## 4. Lane Register And Ratings

| Lane | Status | Quality | Evidence | Good | Weak | Biggest risk | Next action |
| --- | --- | ---: | --- | --- | --- | --- | --- |
| A. Core architecture / solution structure | GREEN with caveats | 4 | Solution/project files and composition root | Good separation of Core/Infrastructure/API/Composition/App/Tools/Tests | Large API factory and large smoke runner | Maintenance friction as lanes accumulate | Add architecture map and dependency checks |
| B. Local API / WebView host | GREEN with caveats | 4 | Local API factory, static dist serving, route map | Loopback default, static dist host, health/auth/session endpoints | Stale dist detection mostly procedural | Operator sees old UI if build/restart discipline fails | Add asset stamp/startup warning gate |
| C. Authentication / users / roles / permissions | GREEN with caveats | 4 | Local permission guards and USER/LAN handoff | Loopback + cookie session + permission constants | Needs more runtime negative tests for every role | Permission drift as endpoints grow | Run role matrix live tests |
| D. POS business runtime | GREEN with caveats | 3 | CoreSmoke POS STAB checks and route registration | Checkout/shift/sales/inventory/user/backup lanes represented | Runtime proof not rerun in this audit | Passing smoke may hide workflow or data defects | Rerun live POS operator scripts on real DB |
| E. LAN / remote POS | GREEN with caveats | 4 | LAN-M16 report and remote POS authorization source | Strong header-bound trust, terminal/handshake/session/permission layers | Durability and recovery under multi-terminal load still risky | Session/token/handshake edge cases | Multi-terminal soak + disconnect/restart tests |
| F. Frontend / React / WebView UI | GREEN with caveats | 3 | React app routing, npm build script, LAN handoff | Host/remote split exists; build script uses TS + Vite | UX path proof is mostly manual or source-level | Hidden broken workflows after backend changes | Run click-path acceptance and stale bundle checks |
| G. RMO/BIR traditional lane | CLOSED/FROZEN engineering candidate; external pending | 3 | CoreSmoke RMO/TRAD/J21 entries and local API comments | Deep schema/reporting/evidence scaffolding | BIR/TWG/legal/external compliance unclaimed | Mistaking engineering readiness for accreditation | Keep frozen; only verify against real BIR checklist externally |
| H. Reporting engine | GREEN with caveats / Crystal parked | 3 | LocalProductionReportEndpoints, NativePdf artifact store/root policy | Native PDF primary, controlled artifact root, hash/manifest checks | Render endpoint still uses unavailable Crystal path; UI/printer proof limited | Export looks ready but operator workflow may not be | Live export/open/print workflow verification |
| I. Licensing local M1 | GREEN automated per maintainer; source strong | 4 | Local validator/file store/status semantics | Offline-first, fail-closed status and feature checks | Runtime endpoint not rerun in this audit | Misconfigured verifier/dev mode assumptions | Keep as baseline; rerun focused smoke |
| J. Licensing local M2 | GREEN automated per maintainer; caveats | 3 | M2 report, install endpoint/source | Controlled install, backup, verifier fail-closed | Live authenticated POST workflow still major proof gap | File replacement/runtime auth edge cases | Local endpoint exercise + Windows replacement test |
| K. Licensing local M3 | GREEN automated per maintainer; passive boundary | 3 | M3 report, enforcement service, entitlement endpoint | Good decision model and API helper | No mass enforcement; endpoint not live-tested here | Assuming licensing enforces product access when it does not | Runtime entitlements test; decide future gate policy |
| L. Installer lane | Parked/protected | 2 | Protected branch state supplied; docs only in this audit | Protected from accidental source changes after restore | Packaging/release artifact not verified | No reliable client installer/release story | Read-only installer audit, then installer M2 separately |
| M. Security / hardening | GREEN with caveats | 4 | Local guard, permission guards, remote POS auth, artifact path policies | Loopback guard, remote bridge rejection, controlled paths | Live adversarial tests sparse | Edge-case bypass via headers/origin/session lifecycle | Security smoke with live HTTP cases |
| N. Data / database / migrations | GREEN with caveats | 3 | DbPaths, composition, migration factory | Controlled ProgramData/dev roots, migrations enumerated | Migration rollback/upgrade/recovery proof unclear | Real customer DB migration failure | Migration rehearsal on copied DBs |
| O. Test infrastructure / CoreSmoke quality | GREEN but uneven | 3 | CoreSmoke Program and lane checks | Massive coverage breadth, focused runners | Source-string and in-memory checks mixed with runtime checks | False confidence from GREEN | Classify checks by runtime depth |
| P. Release readiness | Candidate only | 2 | Architecture + smoke breadth + protected installer lane | App is approaching local pilot shape | Installer, runtime acceptance, UI polish, support docs missing | Shipping before operational proof | Quality cleanup + release rehearsal |
| Q. Salryn Cloud readiness | Architecture-study only | 2 | Licensing M1-M3 local boundaries | Local licensing now has status/install/enforcement concepts | No Cloud contracts, no online activation, no payment sync, no external repo boundary | Coupling cloud to local runtime too early | Separate Cloud M0 study only after local proof |

## 5. Code Quality Findings

### Critical

None found from connector source inspection. This is not equivalent to local test proof.

### High

1. **No local gates run in this audit.** The requested build/CoreSmoke/npm commands remain unverified in this session.
2. **Runtime endpoint confidence is uneven.** Licensing install/entitlements and reporting export have source-level confidence but still need live HTTP/auth proof.
3. **Release packaging is unproven.** Installer lane is protected but not validated here.
4. **RMO/BIR/eSales compliance remains external.** The codebase contains strong engineering scaffolding, but accreditation/transmission/legal status is not a repo claim.

### Medium

1. **CoreSmoke interpretability problem.** Many checks run, but they mix source-string assertions, synthetic in-memory checks, and true runtime integration.
2. **Large route registration surface.** `LocalApiApplicationFactory` maps many independent lanes and will become harder to reason about.
3. **Native PDF reporting is stronger than Crystal, but report workflow remains partly backend-centric.** Crystal is explicitly parked/disabled.
4. **LAN/remote POS durability needs stress.** The boundary design is good; restart/disconnect/duplicate-terminal behavior still needs repeated runtime proof.
5. **Licensing M3 is passive.** It gives future endpoints a shared guard but does not lock current product flows.

### Low

1. Stale WebView/static bundle risk remains operational.
2. Some reports are final-output SHA dependent and cannot embed their own commit SHA accurately.
3. Documentation volume is high; it is useful but can obscure current truth unless indexed.

### Cosmetic

- Historical lane names are long and sometimes difficult to scan.
- Some comments carry lane history that is useful now but may eventually need consolidation.

## 6. Testing Quality Findings

CoreSmoke proves substantial compile/smoke reach. It includes focused runners for licensing M1/M2/M3, RMO/TRAD, reporting/native PDF, LAN, remote POS, POS stabilization, DB safety, cleanup, and security hardening.

What CoreSmoke proves well:

- Important classes compile together.
- Key route strings and guards remain present.
- Many service-level decisions behave under synthetic inputs.
- Some runtime-style checks exercise ephemeral hosts or in-memory services.
- Regressions in lane registration are likely to be caught.

What CoreSmoke does not prove by itself:

- Real operator workflows through browser UI.
- Real Windows file locking, installer permissions, ProgramData ACL behavior.
- Real network/LAN device behavior under drops, restarts, or latency.
- External compliance with BIR/TWG/eSales systems.
- Long-running data durability, migration rollback, or real customer DB upgrade safety.
- Runtime endpoint behavior unless the specific check actually starts the API and performs HTTP calls.

Quality judgment: **CoreSmoke is a good regression net, not a release-certification system.**

## 7. Runtime Proof Gaps

Needs real execution, not only source inspection:

1. `GET /api/license/status` with authenticated local session.
2. `POST /api/license/install` with unauthenticated, non-loopback/remote-header, non-Settings.Manage, and Settings.Manage operators.
3. `GET /api/license/entitlements` with missing/invalid/valid licenses and auth variants.
4. Windows `File.Replace` / fallback replacement behavior for license backups.
5. Full POS flow: login, open shift, add products, checkout, receipt, sales history, void/refund, close shift.
6. Remote POS flow across two terminals with restart and duplicate idempotency.
7. Frontend/WebView stale asset detection and rebuild/restart behavior.
8. Reporting export: generate PDF, verify manifest/hash, open/download/export path, permission denial cases.
9. Database migration from an older real DB copy to current head.
10. Backup/recovery restore drill on a realistic DB.
11. Installer install/uninstall/update, ProgramData permissions, desktop shortcut, and service/process lifecycle.
12. RMO evidence package review against external BIR/TWG checklist.

## 8. Cloud Readiness Assessment

Do not start Cloud implementation from this repo state.

A separate Salryn Cloud M0 architecture-only study is acceptable only if it stays outside implementation and answers contract questions:

- What local licensing facts are exported, if any?
- What remains offline-first when cloud is absent?
- What local enforcement decisions must never depend on online payment status?
- How can cloud sync be added without breaking local POS operation?
- What signing/verifier/public-key boundary is needed before production licensing?
- What data must never leave the local device by default?

Cloud readiness rating: **2/5 for implementation**, **3/5 for architecture study**.

Reason: Licensing M1-M3 gives a local status/install/enforcement vocabulary, but runtime proof, installer proof, release packaging, and policy boundaries need cleanup before internet-facing systems are attached.

## 9. Recommended Next Order

1. **Quality cleanup / evidence classification.** Classify CoreSmoke checks as source-only, synthetic behavior, API runtime, DB runtime, UI/source, or manual acceptance.
2. **Endpoint live verification.** Run live HTTP tests for licensing M1/M2/M3, auth/session/permission denials, reporting export, and remote POS authorization.
3. **Runtime proof pack.** Record scripts/logs/screenshots for POS, LAN, remote POS, reporting export, backup/recovery, and DB migration.
4. **Installer/release preparation.** Audit `KIRCH-INSTALLER-M1` read-only, then implement installer work only in a dedicated lane.
5. **Frontend workflow polish.** Verify real operator paths and stale asset handling.
6. **Security hardening pass.** Live negative tests for local-only, remote bridge, path traversal, auth/role boundaries, and secrets.
7. **Separate Salryn Cloud M0 architecture-only study.** No implementation until the local release baseline is more evidence-backed.

## 10. Non-Claims

This audit does not claim:

- production licensing/legal approval
- BIR approval
- eSales production transmission
- Salryn Cloud implementation
- Vercel licensing
- payment/subscription sync
- online activation
- installer release
- production reporting certification
- production-grade quality promotion

## 11. Connector Commands / Actions Actually Performed

No local PowerShell commands were run.

Connector actions performed:

```text
fetch_file Salryn.sln
fetch_file project files and selected source files
fetch_file LAN and licensing handoff reports
fetch_file CoreSmoke registration slices
compare_commits M2 base..M3 accepted SHA
compare_commits accepted M3 SHA..accepted M3 branch after correction
update_ref restored KIRCH-LICENSING-M3-LOCAL-ENFORCEMENT-BOUNDARIES to 0c805899f5a83135ec3be582edf3dcb3359263cc after accidental placeholder write
create_branch KIRCH-QUALITY-A0-CODEBASE-LANE-AUDIT from 0c805899f5a83135ec3be582edf3dcb3359263cc
create_file this report on KIRCH-QUALITY-A0-CODEBASE-LANE-AUDIT only
```

## 12. Evidence Notes From Source Inspection

- `Salryn.sln` includes `Salryn.Core`, `Salryn.Infrastructure`, `Salryn.App.WinForms`, `Salryn.Tests`, `Salryn.Tools.InfrastructureSmoke`, `Salryn.Tools.CoreSmoke`, `Salryn.Host.Local`, `Salryn.Tools.CheckoutLocalHostSmoke`, `Salryn.Api.Local`, `Salryn.Composition.Local`, and `Salryn.Desktop.WebView`.
- `Salryn.Core` targets `net10.0` with nullable/implicit usings and no package references.
- `Salryn.Infrastructure` references Core and owns SQLite plus PDFsharp/MigraDoc dependencies.
- `Salryn.Api.Local` is the ASP.NET Core local API project and references Composition.Local, Core, Host.Local, and Infrastructure.
- `src/Salryn.App.Web/package.json` defines `npm run build` as `tsc -b && vite build && node scripts/write-build-stamp.mjs`.
- `LocalApiApplicationFactory` defaults to `http://127.0.0.1:5299`, initializes database, maps static WebView assets, auth/session, license, dashboard, operator, checkout, users, LAN, remote POS, RMO/reporting, and fallback routes.
- `LocalApiLocalAccessGuard` requires loopback and rejects requests carrying remote bridge headers.
- `LocalApiPermissionGuards` contains explicit permissions including `Settings.Manage`, `Users.Manage`, `Sales.Create`, and `Shift.OpenClose`.
- `RemotePosApiAuthorization` requires terminal/handshake headers and host-issued operator session tokens; cookie-only trust is explicitly rejected.
- Native PDF reporting uses controlled artifact roots, safe relative paths, hash checks, and manifests.
- Licensing M3 report states M3 is passive and does not mass-enforce current product flows.

## 13. Final Recommendation

Proceed to a **separate Salryn Cloud M0 architecture-only study** only if Kirch wants design planning. Delay Cloud implementation.

Before Cloud implementation, run local gates and produce a runtime proof pack. The codebase is well-built enough to continue, but not evidence-complete enough to attach cloud licensing/payment/sync logic without increasing operational risk.
