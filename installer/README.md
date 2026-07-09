# Salryn.Installer (WiX — M1B)

First real MSI candidate packaging for **Salryn.Api.Local** + React `dist`.

## Status

- M1B: Program Files install layout, Start Menu shortcut, ProgramData preservation policy, staged harvest.
- Build via `tools/installer/Build-SalrynMsi.ps1` (preferred).
- Requires NuGet restore of **WixToolset.Sdk/5.0.2**. Global `wix` CLI is optional.

## Install layout

| Path | Content |
|------|---------|
| `%ProgramFiles%\Salryn\` | `Salryn.Api.Local.exe`, DLLs, `dist\` (React) |
| `%ProgramData%\Salryn\` | Created if missing; **data preserved on upgrade/uninstall** |
| `%ProgramData%\Salryn\data\salryn.db` | Production DB (runtime-owned, never packaged) |

## Start Menu

- **Salryn** → `Salryn.Api.Local.exe` (working directory = install folder)
- **No** `--dev` argument
- Operator opens browser to loopback (e.g. `http://127.0.0.1:5299/`)

## ProgramData policy

- MSI does **not** remove `%ProgramData%\Salryn\data` on uninstall
- Upgrade replaces Program Files binaries only
- No `.salryn-dev` references in the package

## Build

```powershell
.\tools\installer\Build-SalrynMsi.ps1 -Version 0.5.0 -DryRun
.\tools\installer\Build-SalrynMsi.ps1 -Version 0.5.0
```

Outputs:

```text
artifacts\installer\staging\Salryn\     # publish + dist
artifacts\installer\msi\Salryn-0.5.0-x64.msi
artifacts\installer\msi\Salryn-0.5.0-x64.msi.sha256.txt
```

If WiX SDK build fails, the script exits non-zero after staging and does **not** invent an MSI.

## Distribution

Manual **GitHub Release** asset upload only. No auto-update, no signing (unsigned MSI), no Vercel/cloud, no licensing enforcement.
