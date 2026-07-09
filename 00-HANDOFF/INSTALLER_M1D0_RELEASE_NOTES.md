# Salryn Installer M1C2 Test Build

**Internal installer test build only. Not production/customer-ready.**

## Includes

- Salryn Launcher
- Start Menu shortcut to launcher
- React dist packaged
- ProgramData ACL hardening
- Local offline runtime

## Not yet validated

- Fresh install on real machine
- Upgrade 0.5.0 to 0.5.1
- ProgramData preservation after uninstall/upgrade

## Not included

- Auto-update
- Licensing
- Vercel/cloud
- RMO/BIR official output
- Customer deployment readiness

## Use

Use only for **Installer M1C3** real-machine testing.

Unsigned MSI: Windows may show SmartScreen / unknown publisher warnings.

Daily POS runtime does not require internet after install (framework-dependent publish still needs .NET 10 runtime on the machine).
