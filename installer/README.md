# Salryn.Installer (WiX skeleton)

This folder holds an optional **WiX** project for INSTALLER-M1.

## Status

- Skeleton only.
- Full component authoring (shortcuts, ProgramData non-deletion, upgrade codes) is **INSTALLER-M1B**.
- `tools/installer/Build-SalrynMsi.ps1` stages the app even when WiX is unavailable.

## Intent

- Install binaries under `%ProgramFiles%\Salryn\`
- Never wipe `%ProgramData%\Salryn\data` on uninstall
- Start Menu launches `Salryn.Api.Local.exe` without `--dev`

## Build

Prefer:

```powershell
.\tools\installer\Build-SalrynMsi.ps1 -Version 0.5.0
```

Requires WiX on PATH and a completed Package definition in M1B.
