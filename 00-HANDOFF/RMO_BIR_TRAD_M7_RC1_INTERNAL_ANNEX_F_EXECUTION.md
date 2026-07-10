# M7-RC1 — Internal Annex F Demonstration Matrix (Recovery)

**Date:** 2026-07-10  
**Base M6-RC1:** `085e353fb02ef8b15c7af0c0df86af30fc0ccb98`  
**Mode:** Internal engineering demonstration only — **NOT a BIR/TWG pass**

## Capability baseline used for this matrix

| Capability | Recovery evidence | Status |
|------------|-------------------|--------|
| M4-RC1 lifecycle runtime | `rmo-bir-trad-document-lifecycle-runtime` | Automated EXECUTED |
| M5-RC1 X/Z + EJ + eSales draft | `rmo-bir-trad-xz-ej-esales-runtime` | Automated EXECUTED |
| M6-RC1 installer artifact integrity | `rmo-bir-trad-installer-validation-runtime` | Automated EXECUTED (install NOT EXECUTED) |
| QA1 automated DB | `rmo-bir-qa1-real-db` | Automated EXECUTED |
| Manual UI / print / operator walkthrough | Human Action Queue | **NOT EXECUTED** |

## Annex F themes

| Theme | Automated | Manual | Result |
|-------|-----------|--------|--------|
| Sequential accountable documents | M2/M3/QA1 + M5 sequence read | Preview numbers | **ENGINEERING PASS** / manual visual **NOT EXECUTED** |
| Reprint without new number | M4-RC1 runtime REPRINT marker | UI reprint | **RUNTIME PASS** / manual **NOT EXECUTED** |
| Void/refund with reason | M4-RC1 void/refund + stock | Operator demo | **RUNTIME PASS** / manual **NOT EXECUTED** |
| Electronic journal append-only | EJ + M2 atomic + lifecycle events | Examiner export review | **RUNTIME PASS** / manual **NOT EXECUTED** |
| X/Z readings | M5-RC1 X + Z finalize runtime | Operator X/Z | **RUNTIME PASS** / full operator demo **NOT EXECUTED** |
| Accumulated grand total | M5-RC1 grand-total read | Operator review | **RUNTIME PASS** / reset **NOT IMPLEMENTED** |
| Tamper controls / activity logs | Append-only EJ + audit events | Security review | **ENGINEERING PASS** (partial) |
| Non-volatile storage | SQLite + QA1 backup/restore | Installer ProgramData | **ENGINEERING PASS** / physical install **NOT EXECUTED** |
| Traditional eSales | M5-RC1 draft CSV | Operator export | **ENGINEERING DRAFT** / **BIR schema unconfirmed** |
| VAT mixed invoice | M3/RC1/RC2 | Visual/print | **ENGINEERING PASS** / manual print **NOT EXECUTED** |
| Non-VAT SSPT/exempt invoice | M1/M3 | Visual/print | **ENGINEERING PASS** / manual print **NOT EXECUTED** |
| Production activation OFF | Activation switch + gates | Confirm UI | **PASS** |
| Checkout unbound to production official posting | Source + gates | Confirm | **PASS** |
| No compliance claim | Source gates | UI review | **PASS** |

## Human Action Queue (still required)

1. QA1 Official Setup manual UI checklist  
2. M3/RC1 visual + HTML/thermal download + browser print + Print-to-PDF (+ physical printer if available)  
3. Operator Annex F walkthrough with watermarked demo data only  

## Non-claims

This matrix is **not** a Certificate of Accreditation, **not** a TWG system demonstration result, **not** authority to issue official invoices, **not** submitted to BIR.
