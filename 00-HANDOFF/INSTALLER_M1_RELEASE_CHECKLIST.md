# INSTALLER-M1 Release Checklist

Use before any public MSI. Do not skip DB preservation tests.

## Pre-build quality

- [ ] Branch is based on current `KIRCH-SANDBOX`
- [ ] Worktree clean
- [ ] `git diff --check`
- [ ] `dotnet build .\tests\Salryn.Tests\Salryn.Tests.csproj /p:BuildProjectReferences=false`
- [ ] `dotnet build .\tools\Salryn.Tools.CoreSmoke\Salryn.Tools.CoreSmoke.csproj /p:BuildProjectReferences=false`
- [ ] Targeted V2 CoreSmoke gates all pass:
  - [ ] `v2-lan-bind-truth`
  - [ ] `v2-lan-client-pairing`
  - [ ] `v2-terminal-lifecycle`
  - [ ] `v2-host-lan-control-ux`
  - [ ] `v2-host-shift`
  - [ ] `v2-host-checkout`
  - [ ] `v2-react-checkout`
- [ ] Full CoreSmoke passes
- [ ] `cd .\src\Salryn.App.Web ; npm run build`

## Package

- [ ] Set version (e.g. `0.5.0`) consistently in notes/tag/script params
- [ ] Run `.\tools\installer\Build-SalrynMsi.ps1 -Version 0.5.0` (or `-DryRun` first)
- [ ] Confirm app publish folder exists under `artifacts\installer\staging\Salryn\`
- [ ] Confirm React `dist\index.html` staged next to `Salryn.Api.Local.exe`
- [ ] If WiX SDK builds: MSI at `artifacts\installer\msi\Salryn-0.5.0-x64.msi`
- [ ] If WiX missing/fails: do **not** invent a fake MSI; finish tooling first
- [ ] Confirm Package.wxs preserves ProgramData (Permanent root; no data remove)

## Integrity

- [ ] Compute SHA-256 of MSI:  
  `Get-FileHash -Algorithm SHA256 .\artifacts\installer\msi\Salryn-0.5.0-x64.msi`
- [ ] Record hash in release notes

## Git / GitHub Release

- [ ] Create annotated tag: `salryn-v0.5.0`
- [ ] Push tag to origin
- [ ] Draft GitHub Release for the tag
- [ ] Upload MSI asset (`Salryn-0.5.0-x64.msi`)
- [ ] Paste SHA-256 into release body
- [ ] Write release notes: features, limits, no RMO/compliance claims
- [ ] Explicitly state: unsigned MSI (if true), manual install, production DB path `%ProgramData%\Salryn`

## Install test (clean machine or VM)

See `00-HANDOFF/INSTALLER_M1C_MANUAL_TEST_REPORT.md` for M1C status and full operator checklist.

- [ ] Install MSI
- [ ] Start Menu entry launches host without `--dev`
- [ ] Browser can open host URL (loopback)
- [ ] Login / basic dashboard works
- [ ] Confirm DB created under `%ProgramData%\Salryn\data\` (not Program Files)
- [ ] Do **not** install on real production/dev host unless explicitly approved

## Upgrade / data preservation

- [ ] Create identifiable data (e.g. product or sale in test store)
- [ ] Install next MSI version over previous
- [ ] Confirm upgrade preserve of DB and data intact
- [ ] Confirm uninstall does not remove `%ProgramData%\Salryn\data` by default

## Uninstall test

- [ ] Uninstall app binaries
- [ ] ProgramData database folder remains unless operator manually deletes
- [ ] No leftover service (M1 must not install a service)

## Forbidden claims

- [ ] No RMO/BIR accreditation claim
- [ ] No “official receipt” claim
- [ ] No auto-update claim
- [ ] No cloud/license dependency claim for daily POS
