# BETA-M1 — Installer / Package / Startup Report

## Branch / base

Branch: `KIRCH-BETA-M1-INSTALLER-PACKAGE-STARTUP`

Base branch: `KIRCH-BETA-M0-READINESS-AUDIT`

Base SHA: `d672db428905946b451ff4b4cd5c5aa555d81d69`

## Scope

BETA-M1 was limited to finding and proving the repo's installer/package/startup path.

No BETA-M2 work was started. No branch promotion was performed. No installer lane ref was modified. No package was created by this connector session.

## Connector limitation

This report is connector-authored. It cannot run local commands, build packages, install the app, launch installed binaries, inspect a local Start Menu/Desktop shortcut, or prove WebView/runtime behavior on a Windows machine.

Therefore any installed-app launch, first-run, login, restart, and gate results are `NOT RUN` unless later filled by local Freehand/Sol/Kirch proof.

## Installer/package path search

Repo-visible search for installer/package tooling did not find a concrete installer implementation.

Searches performed by connector against `Kirch-Nairu/Salryn`:

- `installer setup publish msi nsis wix inno package startup`
- `publish`
- `installer`
- `msi nsis wix inno iss exe shortcut ProgramData`
- `WebView WebView2 host desktop exe startup`

Results:

- No `.wix`, `.wixproj`, `.iss`, NSIS, MSI, installer script, publish profile, packaging script, desktop shortcut script, or dedicated package lane was found by connector search.
- `installer` matched only historical planning documents such as deployment lock / build-order notes, not executable installer assets.

## Existing startup evidence found

The local API project exists as `src/Salryn.Api.Local/Salryn.Api.Local.csproj` and targets `net10.0`.

Runtime startup in `Program.cs` creates the local API app and runs it. Smoke mode exists, but this is still an API executable path, not an installer/package proof.

`LocalApiApplicationFactory` maps the local API endpoints and serves built static frontend assets when `src/Salryn.App.Web/dist/index.html` can be resolved from repository-root search candidates.

M1 risk: this static web asset resolver is repo-root-oriented. It must be proven or adjusted for a packaged/installed layout before beta installer proof can pass.

## Existing data path evidence found

`DbPaths.CreateProduction()` uses `Environment.SpecialFolder.CommonApplicationData/Salryn`.

Production folders defined by `DbPaths`:

- `data`
- `backups`
- `exports`
- `logs`
- `receipts`
- `config`

Production DB path:

- `C:\ProgramData\Salryn\data\salryn.db` on Windows-equivalent CommonApplicationData.

Development DB path remains:

- `<repo>/.salryn-dev/data/salryn.db`

## Existing license path evidence found

Local license file store defaults to:

- `%LOCALAPPDATA%\Salryn\Licensing\license.json`

This is separate from the production DB/config/export/log root under ProgramData and must be included in M2 preservation proof.

## Package/startup proof status

Installer/package path found: `NO`

Package command: `NONE FOUND`

Install location: `NOT APPLICABLE / NOT PROVEN`

Installed app launched: `NO — NOT RUN`

Static frontend loaded from installed app: `NO — NOT RUN`

Local API loaded from installed app: `NO — NOT RUN`

First-run setup proof from installed data path: `NO — NOT RUN`

Admin/login proof from installed app: `NO — NOT RUN`

Restart proof from installed app: `NO — NOT RUN`

App data path: `C:\ProgramData\Salryn` expected from runtime code; not runtime-proven here.

DB path: `C:\ProgramData\Salryn\data\salryn.db` expected from runtime code; not runtime-proven here.

Config path: `C:\ProgramData\Salryn\config` expected from runtime code; not runtime-proven here.

License path: `%LOCALAPPDATA%\Salryn\Licensing\license.json` expected from runtime code; not runtime-proven here.

Logs path: `C:\ProgramData\Salryn\logs` expected from runtime code; not runtime-proven here.

## Decision

`BLOCKED`

Reason: no concrete repo-backed installer/package path was found, and this connector session cannot prove installed-app launch outside `dotnet run`.

M1 must not proceed as passed until one of these is provided and verified locally:

1. Existing installer/package scripts are identified and run successfully, or
2. A new approved packaging lane is created, or
3. Kirch explicitly accepts a temporary non-installer package strategy for private beta proof.

## Required next action before M2

Create or identify an approved packaging/startup path, then locally prove:

- package/build command
- install/test location
- installed app launches outside `dotnet run`
- static frontend loads in installed layout
- local API loads
- first-run setup works from production/test installed data path
- admin login works
- restart login works
- app data, DB, config, license, and logs paths are recorded

## Gates

Not run by this connector session.

Required local gates remain:

```powershell
cd C:\Users\kirch\Salryn
git checkout KIRCH-BETA-M1-INSTALLER-PACKAGE-STARTUP

dotnet build Salryn.sln
dotnet run --project tools/Salryn.Tools.CoreSmoke
npm --prefix src/Salryn.App.Web run build
git diff --check
git status
```

## Non-claims

This M1 report does not claim:

- package created
- installer exists
- installed app launched
- static frontend installed proof
- local API installed proof
- first-run installed proof
- admin/login installed proof
- restart installed proof
- build pass
- CoreSmoke pass
- web build pass
- beta readiness
- production readiness
- BIR/eSales/legal readiness
- branch promotion

## Status

`BLOCKED`
