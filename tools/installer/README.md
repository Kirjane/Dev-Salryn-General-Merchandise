# Salryn Installer (M1C2)

Zero-cost packaging path: **Salryn.Launcher** + **Salryn.Api.Local** + React web shell → **unsigned MSI**.

## Goals

- Publish app + launcher + React dist to a deterministic staging folder
- Build **MSI** via **WiX** (`WixToolset.Sdk`) when restore/build succeeds
- Distribute via **GitHub Releases** (manual download asset)
- Start Menu → **Salryn.Launcher** (starts local host if needed, opens browser)
- Preserve `%ProgramData%\Salryn\data` on upgrade/uninstall
- No auto-update, no licensing enforcement, no cloud runtime, no Vercel

## Non-goals

- Windows Service install
- Automatic firewall rules
- Signing certificates
- Vercel / license server
- Changing LAN or POS runtime behavior
- Deleting or migrating production DB from the installer
- Committing MSI binaries into git

## Prerequisites

- Windows x64
- .NET SDK matching repo (`net10.0`)
- Node.js for `npm run build`
- NuGet access to restore **WixToolset.Sdk/5.0.2** (for MSI)

## Quick commands

```powershell
.\tools\installer\Build-SalrynMsi.ps1 -Help
.\tools\installer\Build-SalrynMsi.ps1 -Version 0.5.0 -DryRun
.\tools\installer\Build-SalrynMsi.ps1 -Version 0.5.0 -Configuration Release
```

Outputs:

```text
artifacts\installer\staging\Salryn\     # Launcher + Api.Local + dist\
artifacts\installer\msi\                # Salryn-<ver>-x64.msi when WiX succeeds
artifacts\installer\msi\*.sha256.txt
artifacts\installer\logs\
```

## Staging layout

```text
staging\Salryn\
  Salryn.Launcher.exe
  Salryn.Api.Local.exe
  *.dll / config / runtimes
  dist\
    index.html
    assets\...
```

## Data directory (production)

When launched **without** `--dev`, Salryn uses:

```text
%ProgramData%\Salryn\data\salryn.db
```

Installer must **never** wipe this path by default.

## Start model (M1C2)

Start Menu → `Salryn.Launcher.exe` → ensure host on loopback → open browser to `http://127.0.0.1:5299/`.

## Release process (GitHub Release asset)

1. Build MSI: `.\tools\installer\Build-SalrynMsi.ps1 -Version 0.5.0`
2. Confirm MSI + `.sha256.txt` under `artifacts\installer\msi\`
3. Create git tag and GitHub Release
4. Upload `Salryn-0.5.0-x64.msi` as release asset (do **not** commit MSI to repo)
5. Paste SHA-256 into release notes
6. State: unsigned MSI, manual install, ProgramData path, no auto-update

See `00-HANDOFF/INSTALLER_M1_RELEASE_CHECKLIST.md` and `00-HANDOFF/INSTALLER_M1C2_LAUNCHER_SIMPLIFICATION_STUDY.md`.
