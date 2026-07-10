# M6-RC1 Installer Validation Study

**Base M5-RC1:** `0e3b21d341c25fe4b954cb0251270a5d220bf332`  
**Installer reference (protected):** `6b9c46676390b8a86a989eca600cb02e406ce865`  
**Decision:** **GO WITH NARROW FIX — FILESYSTEM ARTIFACT VALIDATION + HONEST NOT-EXECUTED INSTALL**

## What counts as M6-RC1 (recovery)

1. Recompute MSI SHA-256 against `artifacts/installer/msi/*.sha256.txt` when artifacts exist.
2. Inventory launcher-publish and MSI presence/size.
3. Confirm installer git ref still resolvable; **do not edit installer branch**.
4. Confirm production activation remains OFF in source.
5. Explicitly mark **physical install / upgrade / uninstall / Program Files write / user DB touch** as **NOT EXECUTED**.

## What is not claimed

- Installed verified
- Real-machine upgrade success
- Production activation
- Sandbox promotion
