# INSTALLER-M1C2 — Launcher Simplification Study

**Date:** 2026-07-09  
**Branch:** `KIRCH-INSTALLER-M1`  
**Base Sandbox:** `1f74cd8b`  
**M1C head at study:** `2db08fb9`

---

## Decision: **GO IMPLEMENT**

| Gate | Result |
|------|--------|
| Launcher can be added with minimal behavior risk | **Yes** — thin WinExe, loopback only |
| MSI Start Menu can target launcher | **Yes** — change shortcut Target |
| No LAN/POS/auth/session change | **Yes** — does not touch API business code |
| Gates can cover | **Yes** — scaffold checks + existing V2 suite |

STOP conditions not met: no lifecycle redesign, API process model is clear (console host on 127.0.0.1:5299), packaging harvest already includes install folder files.

---

## A. Option 1 — `Salryn.Api.Local` + `--open-browser`

| | |
|--|--|
| **Pros** | One process; no extra project |
| **Cons** | Couples product UX to API host; Start Menu still “feels” like an API; browser open must live in server process; harder to show friendly startup errors without UI in API |
| **Runtime changes** | New CLI flag + process lifetime for browser open |
| **Risk** | Medium — touches Api.Local startup path; easier to regress host behavior |

**Not preferred** for M1C2 product UX.

---

## B. Option 2 — Separate `Salryn.Launcher` project (**preferred**)

| | |
|--|--|
| **Pros** | User-facing Start Menu entry; clear errors via MessageBox; API remains headless server; no `--dev`; easy to stage beside `Salryn.Api.Local.exe` |
| **Cons** | Extra binary in MSI; must not kill/restart aggressively |
| **Packaging** | Publish launcher into staging; Start Menu → `Salryn.Launcher.exe` |
| **Implementation** | WinExe, no console; poll `http://127.0.0.1:5299/health`; start Api.Local if down; open browser to host shell only |

### Launcher contract

1. Locate `Salryn.Api.Local.exe` in launcher directory (install folder).  
2. If loopback host not responding → start Api.Local **without** args (no `--dev`).  
3. Wait up to ~25s for `/health`.  
4. Open default browser to `http://127.0.0.1:5299/` (host shell, not `/remote-client`).  
5. On failure, MessageBox with causes: missing .NET, port in use, missing files, AV block.  
6. No admin, no LAN bind, no firewall, no cloud, no licensing, no kill of existing process.

---

## C. Option 3 — Script/batch launcher

| | |
|--|--|
| **Pros** | Trivial authoring |
| **Cons** | Console flash; poor error UX; antivirus friction; feels unprofessional; PowerShell policy issues |
| **Why not** | Not appropriate for product Start Menu entry |

---

## Quality review (pre-implementation)

| Item | Status |
|------|--------|
| MSI does not package `.salryn-dev` | **OK** (design + extract in M1C) |
| MSI does not package `salryn.db` | **OK** |
| MSI does not package repo source/tests | **OK** (publish only) |
| `appsettings.Development.json` | **Present in publish** — non-blocker; not selected without Development env; document only for M1C2 |
| `*.pdb` in package | **Present** — non-blocker size noise; document only |
| Multi-RID SQLite runtimes | **Present** — non-blocker bloat; document only |
| Start Menu target | **M1B:** Api.Local → **M1C2:** Launcher |
| ProgramData preserved | **Designed** (Permanent root; unproven on VM) |
| Release docs | GitHub Releases; no committed MSI |
| README install section | **Missing** → add simple Install Salryn |

---

## Explicit non-goals

- No Sandbox touch / promote  
- No auto-update / licensing / Vercel  
- No firewall / LAN bind from launcher  
- No real machine MSI install in this task  
- No MSI binary committed to git  
