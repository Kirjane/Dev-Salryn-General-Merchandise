# Salryn Installer (M1)

Zero-cost packaging path for **Salryn.Api.Local** + React web shell.

## Goals (M1)

- Publish app + web dist to a staging folder
- Prefer **MSI** via **WiX** when installed
- Distribute via **GitHub Releases** (manual download)
- No auto-update, no licensing enforcement, no cloud runtime

## Non-goals

- Windows Service install
- Automatic firewall rules
- Vercel / license server
- Changing LAN or POS runtime behavior

## Prerequisites

- Windows x64
- .NET SDK matching repo (`net10.0`)
- Node.js for `npm run build`
- Optional: [WiX Toolset](https://wixtoolset.org/) on PATH (`wix` / `candle`/`light` depending on major version)

## Quick commands

```powershell
# Help
.\tools\installer\Build-SalrynMsi.ps1 -Help

# Stage publish + web dist only (no MSI if WiX missing)
.\tools\installer\Build-SalrynMsi.ps1 -Version 0.5.0 -DryRun

# Full attempt (publish + WiX if available)
.\tools\installer\Build-SalrynMsi.ps1 -Version 0.5.0
```

Outputs land under:

```text
artifacts\installer\app\          # published API + staged web dist layout
artifacts\installer\msi\          # MSI when WiX succeeds
artifacts\installer\logs\         # script logs
```

## Data directory (production)

When launched **without** `--dev`, Salryn uses:

```text
%ProgramData%\Salryn\data\salryn.db
```

Installer must **never** wipe this path by default.

## Start model (M1)

Start Menu → `Salryn.Api.Local.exe` (production) → open browser to loopback URL.

## Release process

See `00-HANDOFF/INSTALLER_M1_RELEASE_CHECKLIST.md`.

## Licensing (later)

Not implemented here. Future activation may use internet once; daily POS stays offline with a signed local license file. License backend is a **separate** repo, not this tree.
