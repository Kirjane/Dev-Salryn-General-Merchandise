# Salryn Installer (M1B)

Zero-cost packaging path for **Salryn.Api.Local** + React web shell → **unsigned MSI** candidate.

## Goals

- Publish app + React dist to a deterministic staging folder
- Build **MSI** via **WiX** (`WixToolset.Sdk`) when restore/build succeeds
- Distribute via **GitHub Releases** (manual download asset)
- Preserve `%ProgramData%\Salryn\data` on upgrade/uninstall
- No auto-update, no licensing enforcement, no cloud runtime, no Vercel

## Non-goals

- Windows Service install
- Automatic firewall rules
- Signing certificates
- Vercel / license server
- Changing LAN or POS runtime behavior
- Deleting or migrating production DB from the installer

## Prerequisites

- Windows x64
- .NET SDK matching repo (`net10.0` for app publish; WiX project targets `net8.0` host TFM)
- Node.js for `npm run build`
- NuGet access to restore **WixToolset.Sdk/5.0.2** (for MSI). Global `wix` CLI optional.

## Quick commands

```powershell
# Help
.\tools\installer\Build-SalrynMsi.ps1 -Help

# Stage publish + web dist only (never invokes WiX)
.\tools\installer\Build-SalrynMsi.ps1 -Version 0.5.0 -DryRun

# Full attempt (publish + WiX MSI + SHA-256)
.\tools\installer\Build-SalrynMsi.ps1 -Version 0.5.0 -Configuration Release

# Custom artifact root
.\tools\installer\Build-SalrynMsi.ps1 -Version 0.5.0 -OutputDir artifacts\installer
```

Outputs:

```text
artifacts\installer\staging\Salryn\     # Salryn.Api.Local.exe + dist\
artifacts\installer\msi\                # Salryn-<ver>-x64.msi when WiX succeeds
artifacts\installer\msi\*.sha256.txt    # SHA-256 when MSI exists
artifacts\installer\logs\
```

## Staging layout (Program Files shape)

```text
staging\Salryn\
  Salryn.Api.Local.exe
  *.dll / config / runtimes
  dist\
    index.html
    assets\...
  salryn-installer-stage.txt
```

Runtime resolves web UI from `dist\` next to the exe (production) or repo `src\Salryn.App.Web\dist` (dev).

## Data directory (production)

When launched **without** `--dev`, Salryn uses:

```text
%ProgramData%\Salryn\data\salryn.db
```

Installer must **never** wipe this path by default. Upgrade preserves DB. Uninstall does not remove ProgramData data folder.

## Start model (M1B)

Start Menu → `Salryn.Api.Local.exe` (production, no `--dev`) → open browser to loopback URL.

## Release process (GitHub Release asset)

1. Build MSI: `.\tools\installer\Build-SalrynMsi.ps1 -Version 0.5.0`
2. Confirm MSI + `.sha256.txt` under `artifacts\installer\msi\`
3. Create git tag `salryn-v0.5.0` and GitHub Release
4. Upload `Salryn-0.5.0-x64.msi` as release asset
5. Paste SHA-256 into release notes
6. State: unsigned MSI, manual install, ProgramData path, no auto-update

See `00-HANDOFF/INSTALLER_M1_RELEASE_CHECKLIST.md` and `00-HANDOFF/INSTALLER_M1B_IMPLEMENTATION_STUDY.md`.

## Licensing (later)

Not implemented here. Future activation may use internet once; daily POS stays offline. License backend is a **separate** repo, not this tree.
