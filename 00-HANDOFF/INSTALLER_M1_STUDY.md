# INSTALLER-M1 Study — MSI Release Path (Zero-Cost Scaffold)

**Date:** 2026-07-09  
**Branch:** `KIRCH-INSTALLER-M1` (from `KIRCH-SANDBOX` @ `1f74cd8b`)  
**Mode:** Study + safe scaffold only. No runtime behavior changes. No licensing. No auto-update.

Roadmap confirmation (`POST_PROMOTION_M4A_STABLE_ROADMAP.md` / `QUALITY_M5_STUDY.md`):

1. Quality cleanup — **done**  
2. **Installer prep** ← this lane  
3. RMO/BIR matrix  
4. Reports  
5. UI polish  
6. Licensing  

---

## Decision: **GO IMPLEMENT** (scaffold only)

Installer documentation, publish/staging script, WiX skeleton, and release checklist can land without changing LAN/Remote POS/checkout behavior.

---

## A. App packaging shape

| Question | Finding |
|----------|---------|
| What to package? | **`Salryn.Api.Local`** is the production-capable local host process for the React console + APIs. |
| Runtime entry | `src/Salryn.Api.Local/Program.cs` → `LocalApiApplicationFactory.CreateAsync` → `app.Run()`. |
| Web UI | React build `src/Salryn.App.Web/dist` served as static files when resolvable. |
| How is dist resolved today? | Walks up from base directory / CWD looking for `Salryn.sln`, then `src/Salryn.App.Web/dist`. **Repo-shaped layout.** |
| Production DB | `DbPaths.CreateProduction()` → `%ProgramData%\Salryn\data\salryn.db` (when **not** launched with `--dev`). |
| Dev DB | `.salryn-dev\` under repo when `--dev` / `SALRYN_APP_ENV=Development`. |
| Desktop WebView | `Salryn.Desktop.WebView` is a **dev host**: launches API with `--dev`, often Vite URL. **Not** the M1 primary install target. |
| WinForms | Parallel legacy UI; out of scope for React/LAN install M1. |

### Runtime files needed

- Published `Salryn.Api.Local` output (exe/dlls/runtimes)
- React `dist` (`index.html`, hashed assets, `salryn-build-stamp.txt`)
- .NET runtime (shared framework **or** self-contained publish)

### Must not package

- Source trees, `node_modules`, test projects, tools smoke binaries
- `.salryn-dev`, local SQLite from dev machines
- Secrets, license private keys (none should exist in repo)
- `.bak`, logs, handoff-only studies (optional to exclude from MSI; OK to ship none of `00-HANDOFF`)

### M1B gap (documented, not fixed here)

Published layout under `Program Files` does **not** contain `Salryn.sln`. M1B must either:

1. Stage a minimal layout the existing resolver understands, **or**
2. Add a production web-dist override (env/appsetting) — **behavior change**, separate task.

Scaffold stages web under `src/Salryn.App.Web/dist` relative to publish content root so dry-runs match current resolver when launched from staged folder.

---

## B. Data directory

| Mode | Root | Database |
|------|------|----------|
| Production | `%ProgramData%\Salryn` | `data\salryn.db` |
| Development | `{repo}\.salryn-dev` | `data\salryn.db` |

Also under root: `backups\`, `exports\`, `logs\`, `receipts\`, `config\`.

### Installer policy

- **Never** place production DB under `Program Files`.
- **Never** delete `%ProgramData%\Salryn\data` on uninstall/upgrade by default.
- Upgrade must **preserve** `data\` and prefer copying into `backups\` before any future migration.
- MSI should install app binaries to e.g. `%ProgramFiles%\Salryn\` and leave ProgramData alone.

---

## C. Start mode (M1 recommendation)

| Option | M1? | Notes |
|--------|-----|-------|
| **Start Menu → Salryn.Api.Local.exe (production)** | **Yes** | Simplest; opens host on loopback; operator uses browser. |
| Desktop shortcut same | Yes | Same process |
| Tray app | Later | Extra shell code |
| Windows service | **No for M1** | Not first-class today; lifecycle/auth complications |
| Desktop WebView packaging | Later | Requires packaging WebView2 + production URL to Api.Local (not Vite) |

**M1 recommendation:** Start Menu shortcut launching installed `Salryn.Api.Local.exe` **without** `--dev`. Optional shortcut to `http://127.0.0.1:5299/` (or configured port). No service, no auto firewall.

---

## D. MSI technology

| Option | Recommendation |
|--------|----------------|
| **WiX Toolset v5/v6** | **Preferred** for real MSI when tooling installed |
| VS Installer Projects | Avoid (legacy, hard to CI) |
| Inno Setup | Acceptable non-MSI alternative; not M1 target |

M1 scaffold includes optional WiX project skeleton; build script fails **clearly** if WiX is missing after successful app publish staging.

---

## E. Prerequisites

| Item | M1 stance |
|------|-----------|
| .NET | Target framework **net10.0**. Prefer **framework-dependent** publish for smaller MSI; document runtime install. Self-contained is optional flag later. |
| Windows | Windows 10/11 x64 assumed |
| WebView2 | Not required if M1 is browser-to-local-API only |
| SQLite | Bundled via managed packages in publish |
| Firewall | **No automatic rules.** Manual Private-profile guidance only (existing Host LAN Control text). |

---

## F. Versioning

| Concept | Convention |
|---------|------------|
| Product version | SemVer marketing, e.g. `0.5.0` |
| Installer/MSI version | Same, Windows-compatible `Major.Minor.Patch.0` |
| App build stamp | Existing `salryn-build-stamp.txt` from web build |
| Git tag | `salryn-v0.5.0` |
| MSI asset name | `Salryn-0.5.0-x64.msi` |
| SHA-256 | Publish alongside release notes |

First public installer series can start at **0.5.0** (post LAN/POS candidate) unless maintainer chooses another.

---

## G. Update policy

### M1 (now)

- **Manual** download of MSI from **GitHub Releases**
- User runs MSI
- No auto-update
- No background check

### M2 (later, not now)

- In-app check of GitHub Release/manifest
- Admin confirmation
- SHA-256 verify
- Require closed shift / no active sale
- Backup DB before upgrade
- Launch external installer

---

## H. Licensing policy

### M0 (now)

- **No enforcement**
- Design note only

### M1 later (LICENSE-M1)

- Internet only for install-time / first-run activation
- Signed local license file
- Offline daily POS after activation
- Clear grace policy
- License server: **separate repo** (e.g. `Kirch-Nairu/Salryn-License`), not desktop tree
- Vercel later; Pro likely commercial — **not** required for installer M1

**Hard rule:** Licensing must not make LAN checkout or local sales depend on internet.

---

## I. Zero-cost feasibility

| Question | Answer |
|----------|--------|
| Can Installer M1 complete at **zero platform cost**? | **Yes** — unsigned MSI + GitHub Releases + no Vercel/license server. |
| Hidden later costs | Code signing cert, domains, Vercel Pro, support infra |
| Postpone to stay zero-cost | Signing, auto-update, cloud license, paid CDNs |

---

## M1B readiness criteria (after this scaffold)

1. Production web-dist path works from Program Files layout  
2. WiX Package.wxs complete enough to produce MSI  
3. Start Menu + uninstall without DB wipe  
4. Clean-machine install + upgrade preserve DB  
5. GitHub Release checklist executed once end-to-end  

---

## Out of scope (this branch)

- RMO/BIR, reports, UI polish, licensing code  
- Runtime internet dependency  
- Sandbox promotion  
- Changing LAN/Remote POS/session semantics  
