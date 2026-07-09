# INSTALLER-M1C Manual Test Report

**Date:** 2026-07-09  
**Branch:** `KIRCH-INSTALLER-M1`  
**Mode:** Artifact re-verify + package payload inspection + **manual install deferred** (no clean VM).

---

## 1. Source stamp

| Item | Value |
|------|--------|
| Branch | `KIRCH-INSTALLER-M1` |
| Starting HEAD | `4cceaead` — Implement Installer M1B MSI candidate |
| Final HEAD | *(see commit after this report; same if only docs)* |
| `origin/KIRCH-INSTALLER-M1` | `4cceaead` at stamp start |
| `origin/KIRCH-SANDBOX` | `1f74cd8b` (**untouched**) |
| Ahead / behind Sandbox | **2 ahead / 0 behind** at stamp start |
| Worktree | Clean at stamp; report commit may add this file only |

---

## 2. MSI artifact

| Item | Value |
|------|--------|
| Version | `0.5.0` |
| Path | `artifacts\installer\msi\Salryn-0.5.0-x64.msi` |
| SHA-256 (final M1C rebuild after gates/npm) | `94AF79EBC3DFF3F9B0AB762963D39576AD10A94EFF1C983886935F9A657DFA19` |
| File size | 23 339 008 bytes (~22.3 MB) |
| Signed / unsigned | **Unsigned** (`Get-AuthenticodeSignature` → NotSigned) |
| Git tracked? | **No** (`.gitignore` → `artifacts/`) |
| SHA file | `artifacts\installer\msi\Salryn-0.5.0-x64.msi.sha256.txt` (matches final build) |

**Note:** MSI SHA changes on every rebuild (publish timestamps / web stamp). M1B SHA (`82BCD737…`) and mid-M1C SHA (`0AEE1650…`) are historical. Always recompute SHA after rebuild before any Release upload.

### Staging layout (pre-MSI)

| Check | Result |
|-------|--------|
| `staging\Salryn\Salryn.Api.Local.exe` | Present |
| `staging\Salryn\dist\index.html` | Present |
| `staging\Salryn\dist\assets\` | Present |
| `.salryn-dev` in stage | **Absent** |
| `salryn.db` in stage | **Absent** |

### Non-install payload extract (`msiexec /a` → `artifacts\installer\m1c-extract`)

| Check | Result |
|-------|--------|
| Extract exit code | 0 |
| `PFiles64\Salryn\Salryn.Api.Local.exe` | Present |
| `PFiles64\Salryn\dist\index.html` | Present |
| `PFiles64\Salryn\dist\assets\` | Present |
| `.salryn-dev` / `salryn.db` / `tests\` / `node_modules` in payload | **0 hits** |
| Program Files / Start Menu / ProgramData on host modified by extract? | **No** (admin extract only under `artifacts\`) |

**This is package inspection only — not a fresh install test.**

---

## 3. Test environment

| Item | Value |
|------|--------|
| Machine / VM | **No clean VM available.** Hyper-V `Get-VM` not available on host. |
| Host identity (build machine only) | `DESKTOP-5KEC7T8` (dev machine — **not used for MSI install**) |
| Windows version (host) | Windows 10 NT 10.0.19045 (x64) |
| Architecture | AMD64 |
| .NET runtime on host | **Yes** — `Microsoft.AspNetCore.App 10.0.9` and `Microsoft.NETCore.App 10.0.9` present |
| Internet required for daily POS | **No** (policy) |
| Why install not run | Policy: do not install over real dev machine without explicit approval; no sacrificial VM |

### Prerequisite finding (for future VM)

- MSI is **framework-dependent** (default publish).
- Clean VM **must** have **.NET 10** desktop/ASP.NET shared runtime (or use future self-contained publish).
- Missing runtime on VM is a **documented prerequisite**, not an MSI packaging failure.
- Unsigned MSI may show SmartScreen / “unknown publisher” — **not** an M1C failure.

---

## 4. Fresh install result

| Check | Result |
|-------|--------|
| Install success | **not run** |
| Program Files layout | **not run** (payload extract suggests `Program Files\Salryn\` layout) |
| React dist present | **not run** (payload extract: **yes** under `dist\`) |
| Start Menu shortcut | **not run** |
| App launch | **not run** |
| Loopback shell | **not run** |
| `/remote-client` | **not run** |
| Dev files absent | **not run** (payload extract: no `.salryn-dev` / no DB) |

---

## 5. ProgramData preservation result

| Check | Result |
|-------|--------|
| DB path | Expected: `%ProgramData%\Salryn\data\salryn.db` (runtime) |
| Marker survived uninstall | **not run** |
| DB survived uninstall | **not run** |
| ProgramData deleted | **not run** |

**Design expectation (from M1B):** Permanent ProgramData root component; no harvest of `data\`; no RemoveFolder on data. **Must be proven on VM.**

---

## 6. Upgrade result

| Check | Result |
|-------|--------|
| 0.5.0 → 0.5.1 tested | **not run** |
| Upgrade success | **not run** |
| Marker survived | **not run** |
| App launch after upgrade | **not run** |

How to build upgrade MSI when VM is ready:

```powershell
.\tools\installer\Build-SalrynMsi.ps1 -Version 0.5.1
# → artifacts\installer\msi\Salryn-0.5.1-x64.msi
```

---

## 7. Issues found

| Severity | Issue |
|----------|--------|
| **none (blocker)** | No install blockers found; install itself **not run**. |
| Non-blocker | Package includes `*.pdb` symbols (size/debug noise). |
| Non-blocker | Package includes `appsettings.Development.json` (not selected by runtime without Development env). |
| Non-blocker | SQLite native `runtimes\` includes non-Windows RIDs (android/ios/browser) — publish bloat, not functional install bug. |
| Process | Clean Windows VM still required for M1C pass criteria. |

**Fixes applied in M1C:** none (no install failure to fix).

---

## 8. Honest status

* Fresh install test: **not run**
* Upgrade test: **not run**
* ProgramData preservation: **not run**
* Start Menu shortcut: **not run**
* React dist installed: **not run** (payload extract: present in MSI)
* Runtime internet dependency: **no**
* Auto-update: **not implemented**
* Licensing: **not implemented**
* Vercel/cloud: **not implemented**
* Sandbox: **untouched**
* Ready for GitHub Release dry-run: **no** (wait until fresh install + ProgramData preservation pass on clean VM)

---

## 9. Operator checklist (for clean VM)

Copy to VM:

1. `Salryn-0.5.0-x64.msi`
2. `Salryn-0.5.0-x64.msi.sha256.txt`

On VM record:

- [ ] Windows version + architecture
- [ ] .NET 10 runtime installed? (if no → install ASP.NET Core / .NET runtime 10, retest)
- [ ] SmartScreen / unsigned warning observed (expected)

### Fresh install

- [ ] Run MSI (no silent `/qn` for first pass; observe UI)
- [ ] `%ProgramFiles%\Salryn\Salryn.Api.Local.exe` exists
- [ ] `%ProgramFiles%\Salryn\dist\index.html` exists
- [ ] No `.salryn-dev` under Program Files
- [ ] Start Menu → Salryn exists; target = Api.Local.exe; **no** `--dev`
- [ ] Launch host; open `http://127.0.0.1:5299/` (or console-printed URL)
- [ ] Host shell loads; `/remote-client` loads; assets load

### ProgramData marker

```powershell
New-Item -ItemType Directory -Force -Path "$env:ProgramData\Salryn\data" | Out-Null
Set-Content "$env:ProgramData\Salryn\data\m1c-preserve-marker.txt" "M1C $(Get-Date -Format o)"
```

- [ ] Note DB path/timestamp if `salryn.db` created after launch
- [ ] Uninstall via Apps & Features
- [ ] Program Files Salryn removed
- [ ] Start Menu removed
- [ ] Marker file **still exists**
- [ ] DB still exists if created
- [ ] Data folder **not** deleted

### Upgrade

- [ ] Install 0.5.0 → create marker → install 0.5.1 over it
- [ ] Marker remains; host launches; binaries updated

### Blocker rule

If ProgramData data is deleted on uninstall → **STOP**, do not promote, file installer Permanent/Component fix.

---

## 10. Policy confirmation (M1C)

| Policy | Status |
|--------|--------|
| Installer target MSI | Yes |
| Distribution GitHub Release asset (later) | Yes |
| Offline-capable runtime | Yes |
| Licensing | Not implemented |
| Auto-update | Not implemented |
| ProgramData DB preserved | Designed; **unproven on VM** |
| No automatic firewall rules | Yes |
| No Sandbox touch / no promote | Yes |

---

## 11. Next step

**INSTALLER-M1C-RERUN** on a clean Windows VM using §9 checklist, **or** proceed only after that to **INSTALLER-M1D GitHub Release dry-run**.
