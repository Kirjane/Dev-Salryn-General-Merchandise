# SALRYN TRADITIONAL CRM/POS RECOVERY FINAL REPORT

**Date:** 2026-07-10  
**Program:** RMO 24-2023 Traditional CRM/POS readiness recovery (engineering)

## 1. Superseded old branch chain (archival only)

| Step | Approx tip | Note |
|------|------------|------|
| M4 scaffold | `d47ec3a8…` | Marker-only lifecycle |
| M5 scaffold | `fef77ad2…` | Source-string gates |
| M6 scaffold | `a9bc24e9…` | Inventory-only |
| M7 scaffold | `30e335b3…` | Matrix without recovery proof |
| M8 scaffold | `e35a009a…` | Package on unverified caps |

Do **not** delete these branches; do **not** treat them as runtime complete.

## 2. Recovery branch / SHA chain

| Step | Branch | Tip |
|------|--------|-----|
| M4-RC1 | `…M4-RC1-LIFECYCLE-COMPLETION` | `115ad23f62ab64e0d8adb62e9c6cda3e131bfaa5` |
| M5-RC1 | `…M5-RC1-XZ-EJ-ESALES-RUNTIME` | `0e3b21d341c25fe4b954cb0251270a5d220bf332` |
| M6-RC1 | `…M6-RC1-INSTALLER-VALIDATION` | `085e353fb02ef8b15c7af0c0df86af30fc0ccb98` |
| M7-RC1 | `…M7-RC1-ANNEX-F-EXECUTION` | `a405b8d419896078aa51c2ba927517e20f937be2` |
| M8-RC1 | `…M8-RC1-EACCREG-PACKAGE-PREP` | *(commit tip)* |

## 3. Sandbox / installer

| Ref | SHA | Status |
|-----|-----|--------|
| Sandbox | `1f74cd8bcaca1a5df487aa61677ee9829dd7fedb` | **Untouched** |
| Installer | `6b9c46676390b8a86a989eca600cb02e406ce865` | **Reference only; not edited** |

## 4. Genuine M4 lifecycle result

Migration v16 + `SqliteOfficialDocumentLifecycleCompletionService`: reprint with REPRINT marker, void (sale+stock), refund balance, idempotency, session actor, runtime gate **green**.

## 5. Genuine M5 X/Z/EJ/eSales result

X-reading + Z finalize (duplicate reject), EJ plain-text, eSales draft `SALRYN_TRAD_ESALES_DRAFT_V1`, grand-total read, **BIR eSales schema unconfirmed**, reset **not implemented**. Runtime gate **green**.

## 6. Actual M6 installer/real-machine result

MSI SHA-256 verified, launcher present, installer ref resolvable. **Physical install / Program Files / user DB / upgrade: NOT EXECUTED.** Not installed-verified.

## 7. Executed M7 Annex F matrix

`RMO_BIR_TRAD_M7_RC1_INTERNAL_ANNEX_F_EXECUTION.md` rebuilt on recovery evidence. Manual operator rows **NOT EXECUTED**. Not a TWG pass.

## 8. Rebuilt M8 package inventory

`RMO_BIR_TRAD_M8_RC1_EACCREG_APPLICATION_PACKAGE_PREP.md` — based on verified RC1 capabilities only. **Not submitted.**

## 9. Gate table (recovery-relevant)

| Gate | Result |
|------|--------|
| `rmo-bir-trad-document-lifecycle-runtime` | Pass |
| `rmo-bir-trad-xz-ej-esales-runtime` | Pass |
| `rmo-bir-trad-installer-validation-runtime` | Pass |
| `rmo-bir-trad-annex-f` | Pass |
| `rmo-bir-trad-eaccreg-package` | Pass (M8) |
| Prior M1–M3 / RC1–RC2 / full CoreSmoke at M4/M5 | Pass at those milestones |

## 10. Human Action Queue

1. QA1 Official Setup manual UI checklist  
2. Visual + HTML/thermal download + browser print + Print-to-PDF (+ physical printer)  
3. Operator Annex F walkthrough (watermarked demo only)  
4. Applicant legal identity / SEC-DTI / signatures / notarization  
5. Kirch explicit authorization before any eAccReg portal filing  

## 11. Applicant / legal / external blockers

Legal identity, SEC/DTI, notarization, portal account/fees, Kirch authorization, BIR/TWG evaluation.

## 12. Honest status distinctions

| State | Value |
|-------|-------|
| Implemented (engineering recovery) | Yes |
| Runtime verified (automated) | Yes (M4–M6-RC1 + cited gates) |
| Manually verified | **Pending Kirch** |
| Installed verified | **No** |
| Internal Annex F passed | **Partial** (automated matrix; manual not executed) |
| Application-ready | **After Human Action Queue** |
| Submitted | **No** |
| BIR acknowledged | **No** |
| TWG demonstrated | **No** |
| Accredited/approved | **No** |
| Production activation | **OFF** |

## 13. Exact next action requiring Kirch authority

Complete manual acceptance (items 1–3), fill legal docs (item 4), then **explicitly authorize** eAccReg submission. Engineering must not file.
