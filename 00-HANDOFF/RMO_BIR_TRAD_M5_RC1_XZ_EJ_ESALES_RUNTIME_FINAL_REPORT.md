# M5-RC1 X/Z + EJ + eSales Runtime — Final Report

**Branch:** `KIRCH-RMO-BIR-TRAD-M5-RC1-XZ-EJ-ESALES-RUNTIME`  
**Base (M4-RC1 tip):** `115ad23f62ab64e0d8adb62e9c6cda3e131bfaa5`  
**Date:** 2026-07-10

## 1. SHAs

| Item | Value |
|------|--------|
| Predecessor M4-RC1 | `115ad23f62ab64e0d8adb62e9c6cda3e131bfaa5` |
| Final tip | *(after commit)* |
| Sandbox | `1f74cd8bcaca1a5df487aa61677ee9829dd7fedb` (untouched) |
| Installer | `6b9c46676390b8a86a989eca600cb02e406ce865` (untouched) |

## 2. Study decision

**GO WITH NARROW FIX** — runtime traditional reporting; **do not invent BIR eSales transmission schema**.

## 3. Delivered

| Capability | Status |
|------------|--------|
| X-reading on isolated SQLite | Runtime proven |
| Z-reading finalize + duplicate reject | Runtime proven; no sequence advance |
| EJ plain-text export | `SALRYN_TRAD_EJ_PLAINTEXT_V1` |
| Traditional eSales draft CSV | `SALRYN_TRAD_ESALES_DRAFT_V1` |
| BIR authoritative eSales schema | **Unconfirmed** (`false`) |
| Grand total read | Runtime proven |
| Grand total reset | **Not implemented** |
| Production activation | OFF |

## 4. Gates

```text
--only rmo-bir-trad-xz-ej-esales
--only rmo-bir-trad-xz-ej-esales-runtime
Full CoreSmoke (with M4-RC1 + M5-RC1)
```

## 5. Hard boundary (honest)

Authoritative BIR monthly eSales file schema is **not productized**. Draft export is engineering/demo only. Not submitted. Not accredited.

## 6. Next

M6-RC1 installer execution evidence (without user DB risk; installer branch not edited).
