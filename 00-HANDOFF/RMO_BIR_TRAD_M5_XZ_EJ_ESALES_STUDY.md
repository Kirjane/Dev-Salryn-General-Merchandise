# RMO-BIR TRAD-M5 — X/Z, EJ Export, Traditional eSales Study

**Base M4:** `d47ec3a85de637f1087b15f55fe88dac1cad5422`  
**Decision:** **GO WITH NARROW FIX — INTERNAL TRADITIONAL REPORTING + EXPLICIT eSALES SCHEMA BOUNDARY**

## Decisions
1. **X/Z:** Existing OfficialXReadingService / OfficialZReadingService remain the engines; host facade exposes status and does not claim production Z legal output.
2. **EJ export:** Examiner-readable export via existing evidence package path + deterministic plain-text listing from EJ snapshots.
3. **eSales:** Ship **internal traditional monthly draft export** (`SALRYN_TRAD_ESALES_DRAFT_V1`) from immutable EJ official sales. Exact BIR monthly eSales transmission file schema is **not invented** as legal submission format — marked `BirSchemaAuthoritativeConfirmationRequired`.
4. **Grand total / reset:** Read-only grand total from EJ official document amounts; reset counter remains **not implemented** (no unsafe reset without source-backed design).

## Hard boundary
No claim of successful eSales BIR submission. Activation remains OFF.
