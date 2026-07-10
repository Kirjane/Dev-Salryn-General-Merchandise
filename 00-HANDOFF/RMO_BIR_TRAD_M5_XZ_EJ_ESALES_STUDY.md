# RMO-BIR TRAD-M5 / M5-RC1 — X/Z, EJ Export, Traditional eSales Study

**Base M4-RC1:** `115ad23f62ab64e0d8adb62e9c6cda3e131bfaa5`  
**Decision:** **GO WITH NARROW FIX — RUNTIME TRADITIONAL REPORTING + EXPLICIT eSALES SCHEMA BOUNDARY**

## Decisions
1. **X/Z:** Existing `OfficialXReadingService` / `OfficialZReadingService` remain the engines; runtime gate proves them on isolated SQLite. No claim of production-accredited Z legal output.
2. **EJ export:** Deterministic plain-text listing from immutable EJ snapshots (`SALRYN_TRAD_EJ_PLAINTEXT_V1`) + existing evidence package path.
3. **eSales:** Internal traditional monthly draft export (`SALRYN_TRAD_ESALES_DRAFT_V1`) from EJ. Exact BIR monthly eSales transmission schema is **not invented** — `BirAuthoritativeSchemaConfirmed = false` (hard boundary).
4. **Grand total / reset:** Read-only grand total from EJ official document amounts; reset counter remains **not implemented**.

## Hard boundary
No claim of successful eSales BIR submission. Activation remains OFF. Malformed snapshot amounts must not invent legal totals beyond available snapshot fields.

## Runtime gate
`rmo-bir-trad-xz-ej-esales-runtime`
