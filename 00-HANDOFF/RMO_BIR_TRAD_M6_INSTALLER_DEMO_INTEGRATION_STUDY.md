# RMO-BIR TRAD-M6 — Installer Demo Integration Study

**Base M5:** `fef77ad22c88f8180a1ca8686052c928687000ba`  
**Installer lane (protected):** `KIRCH-INSTALLER-M1` @ `6b9c46676390b8a86a989eca600cb02e406ce865`  
**Decision:** **GO WITH NARROW FIX — READ-ONLY INTEGRATION VALIDATION (NO INSTALLER SOURCE EDITS)**

## Scope
- Verify installer artifacts/project presence against known installer lane SHA.
- Document ProgramData upgrade/backup expectations for demo.
- Do **not** modify `KIRCH-INSTALLER-M1` or force MSI rebuild unless already available.
- Real-machine install/upgrade/uninstall evidence remains **manual** unless environment allows non-destructive dry checks.

## Non-claims
No production activation. No Sandbox promotion. Installer branch untouched.
