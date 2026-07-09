# Salryn.Installer (WiX — M1C2)

MSI packaging for **Salryn.Launcher** + **Salryn.Api.Local** + React `dist`.

## Status

- M1C2: Start Menu targets **Salryn.Launcher.exe** (starts host if needed, opens browser).
- Build via `tools/installer/Build-SalrynMsi.ps1` (preferred).
- Requires NuGet restore of **WixToolset.Sdk/5.0.2**.

## Install layout

| Path | Content |
|------|---------|
| `%ProgramFiles%\Salryn\Salryn.Launcher.exe` | User-facing Start Menu target |
| `%ProgramFiles%\Salryn\Salryn.Api.Local.exe` | Local host process (not Start Menu target) |
| `%ProgramFiles%\Salryn\dist\` | React shell |
| `%ProgramData%\Salryn\` | Created if missing; **data preserved on upgrade/uninstall** |
| `%ProgramData%\Salryn\data\salryn.db` | Production DB (runtime-owned, never packaged) |

## Start Menu

- **Salryn** → `Salryn.Launcher.exe` (working directory = install folder)
- Launcher opens `http://127.0.0.1:5299/` (host shell only)
- **No** `--dev` argument
- Does not open Remote POS (`/remote-client`) as the default URL

## ProgramData policy

- MSI does **not** remove `%ProgramData%\Salryn\data` on uninstall
- Upgrade replaces Program Files binaries only
- No `.salryn-dev` references in the package

## Quality notes (non-blockers)

- Publish may include `*.pdb`, `appsettings.Development.json`, and multi-RID SQLite native libs — size noise only; not selected as production DB or dev mode.
- MSI does not package source, tests, `node_modules`, `.salryn-dev`, or `salryn.db`.

## Build

```powershell
.\tools\installer\Build-SalrynMsi.ps1 -Version 0.5.0 -DryRun
.\tools\installer\Build-SalrynMsi.ps1 -Version 0.5.0
```

If WiX SDK build fails, the script exits non-zero after staging and does **not** invent an MSI.

## Distribution

Manual **GitHub Release** asset upload only. Do not commit MSI binaries into the repo. No auto-update, no signing (unsigned MSI), no Vercel/cloud, no licensing enforcement.
