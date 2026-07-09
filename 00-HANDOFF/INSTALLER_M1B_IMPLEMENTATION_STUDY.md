# INSTALLER-M1B Implementation Study — First Real MSI Candidate

**Date:** 2026-07-09  
**Branch:** `KIRCH-INSTALLER-M1`  
**Base Sandbox:** `1f74cd8b`  
**M1 head at study:** `24105313`  
**Mode:** Study → GO IMPLEMENT (staging + WiX package + small web-dist path fix only).

---

## Decision: **GO IMPLEMENT**

| Gate | Result |
|------|--------|
| Staging layout can be deterministic | **Yes** — publish + `dist\` beside exe |
| MSI packages staged files without touching production DB | **Yes** — binaries only under Program Files |
| ProgramData preservation expressible in WiX safely | **Yes** — no data files harvested; optional permanent root create; no RemoveFolder on data |
| Runtime changes needed | **Small only** — production web-dist candidates next to exe; no LAN/POS/auth change |
| WiX on PATH | **No global `wix` CLI** — use `WixToolset.Sdk` via `dotnet build` on `.wixproj` |
| Data-path / web-dist ambiguity that risks data loss | **No** — production path already clear in `DbPaths` |

If WiX SDK restore/build fails on a machine, script must **fail clearly** after successful staging; never invent MSI success.

---

## A. Publish shape

| Question | Answer |
|----------|--------|
| Exact publish command | `dotnet publish src\Salryn.Api.Local\Salryn.Api.Local.csproj -c Release -o <stage> --self-contained false /p:UseAppHost=true` |
| Framework-dependent or self-contained? | **Framework-dependent** (default). Optional `-PublishMode self-contained` for offline runtime bundle later. |
| Staged output directory | `artifacts\installer\staging\Salryn\` (publish root) |
| React dist relative to Api.Local | **`dist\` next to `Salryn.Api.Local.exe`** (`index.html`, `assets\...`) |
| Does `LocalApiApplicationFactory` resolve static web after install? | **After M1B path fix: yes.** Dev still uses `Salryn.sln` → `src\Salryn.App.Web\dist`. Production also checks `BaseDirectory\dist` and `BaseDirectory\wwwroot`. |

Also stage a tiny `Salryn.sln` marker for backward compatibility if CWD differs, but primary layout is `dist\`.

---

## B. Web dist path

| Context | Behavior |
|---------|----------|
| Current dev | Walk up from base/CWD for `Salryn.sln`, then `src\Salryn.App.Web\dist` |
| Installed Program Files | No real solution file; must resolve **beside the exe** |
| Layout that serves `/`, `/remote-client`, assets | Physical `dist\index.html` + `dist\assets\*` under static file provider; SPA fallback already maps non-API paths to `index.html` |
| Code change? | **Yes, small:** add production candidates in `ResolveWebDistPath` (no LAN/POS behavior change) |

---

## C. ProgramData

| Question | Answer |
|----------|--------|
| Runtime path when not `--dev` | `DbPaths.CreateProduction()` → `%ProgramData%\Salryn\data\salryn.db` |
| Creates `%ProgramData%\Salryn\data`? | **Yes** — `EnsureDirectories()` on production start / writability probe |
| Must installer create folder? | **Optional.** Prefer runtime creation. WiX may create permanent empty `%ProgramData%\Salryn` only; **never** own/delete `data\salryn.db` |
| Must MSI never remove data folder? | **Yes** — no `RemoveFolder` on ProgramData data; no harvested files under ProgramData; permanent create-only component if present |
| DB preservation documented + design-enforced? | **Yes** — study + checklist + Package.wxs comments + scaffold checks |

Dev DB remains `.salryn-dev` when `--dev` / `SALRYN_APP_ENV=Development`. Shortcuts must **not** pass `--dev`.

---

## D. WiX / MSI

| Question | Answer |
|----------|--------|
| Can current environment build WiX? | Global `wix` CLI **not found**. **Try** `dotnet build installer\Salryn.Installer.wixproj` with `WixToolset.Sdk/5.0.2` (NuGet-restored). |
| Is `wix` CLI / dotnet tool available? | **No** on PATH at M1B stamp |
| Does `.wixproj` build? | Attempted in implementation; success = real MSI candidate |
| Harvest vs hardcode | Use WiX v5 **`Files`** harvest of staged publish dir (`!(bindpath.Publish)\**`) |
| ProductCode / UpgradeCode / version | Stable **UpgradeCode** `B2E8C3A1-4F5D-4E6B-9C1A-8D7E6F5A4B3C`; Product Id auto (`*`); version from `-Version` / MSBuild `SalrynVersion`; **MajorUpgrade** replaces binaries |

---

## E. Shortcut / start behavior

| Question | Answer |
|----------|--------|
| Shortcut | Start Menu → **Salryn** under folder **Salryn** |
| Target | `[INSTALLFOLDER]Salryn.Api.Local.exe` |
| Working directory | `INSTALLFOLDER` (Program Files\Salryn) |
| Arguments | **None** (must **not** pass `--dev`) |
| Auto-open browser? | **No** for M1B — runtime does not safely auto-open browser in production; operator opens loopback URL (documented) |

---

## F. Upgrade / uninstall

| Policy | Rule |
|--------|------|
| Upgrade | Replace Program Files binaries via MajorUpgrade |
| Upgrade DB | **Preserve** `%ProgramData%\Salryn\data` (not in MSI payload) |
| Uninstall | Remove Program Files + Start Menu; **do not** delete ProgramData data folder |
| Migrations | **Deferred** — no installer-driven schema wipe |

---

## G. Zero-cost

| Item | Status |
|------|--------|
| Signing | **None** (unsigned MSI) |
| Cloud / Vercel | **None** |
| Paid service | **None** |
| Distribution | **GitHub Release manual asset only** |
| Auto-update | **No auto-update** (not implemented) |
| Licensing enforcement | **Not implemented** (no enforcement) |
| Runtime internet | **Not required** for daily POS |

---

## Implementation map (M1B)

1. `tools/installer/Build-SalrynMsi.ps1` — stage `staging\Salryn`, dist, optional WiX build, SHA-256  
2. `installer/Package.wxs` + `.wixproj` — real harvest, shortcut, ProgramData policy  
3. `LocalApiApplicationFactory.ResolveWebDistPath` — production `dist` / `wwwroot` candidates  
4. Docs + `V2InstallerScaffoldChecks` expanded for M1B  
5. Gates + DryRun + MSI attempt  

---

## Explicit non-goals (still)

- Do not touch `KIRCH-SANDBOX`  
- No promote, licensing, auto-update, RMO/BIR, Reports, firewall rules  
- No install over real production machine in this task  
- No fake MSI if WiX SDK build fails  
