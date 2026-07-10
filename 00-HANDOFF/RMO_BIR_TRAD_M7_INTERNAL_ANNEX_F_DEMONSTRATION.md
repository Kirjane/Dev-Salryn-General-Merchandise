# RMO-BIR TRAD-M7 — Internal Annex F Demonstration Matrix

**Date:** 2026-07-10  
**Base M6:** `a9bc24e9c9b902bf2d231a97fdf90413ced85121`  
**Mode:** Internal engineering demonstration only — **NOT a BIR/TWG pass**

## Scope
Traditional CRM/POS track, VAT + non-VAT, single-store host, activation OFF for production issuance.

## Matrix (honest evidence)

| Annex F theme | Automated | Manual | Result |
|---------------|-----------|--------|--------|
| Sequential accountable documents | M2/M5 sequence + invoice number evidence | Preview numbers | **ENGINEERING PASS** (automated) / **manual visual NOT EXECUTED** |
| Reprint without new number | M4 reprint facade | UI reprint | **ENGINEERING PASS** / **manual NOT EXECUTED** |
| Void/refund with reason | M4 lifecycle events | Operator demo | **ENGINEERING PASS** / **manual NOT EXECUTED** |
| Electronic journal append-only | EJ triggers + M2 atomic | Examiner export review | **ENGINEERING PASS** / **manual NOT EXECUTED** |
| X/Z readings | Existing engines present; M5 status | Operator X/Z | **ENGINEERING PRESENT** / **full operator demo NOT EXECUTED** |
| Accumulated grand total | M5 grand-total read | Operator review | **ENGINEERING PASS** / **reset NOT IMPLEMENTED** |
| Tamper controls / activity logs | Append-only EJ + audit events | Security review | **ENGINEERING PASS** (partial) |
| Non-volatile storage | SQLite host DB + backup QA1 | Installer ProgramData | **ENGINEERING PASS** / **physical install NOT EXECUTED** |
| Traditional eSales | M5 draft export | Operator export | **ENGINEERING DRAFT** / **BIR schema unconfirmed** |
| VAT mixed invoice | M3/RC1 variants | Visual/print | **ENGINEERING PASS** / **manual print NOT EXECUTED** |
| Non-VAT SSPT/exempt invoice | M3/RC1 variants | Visual/print | **ENGINEERING PASS** / **manual print NOT EXECUTED** |
| Production activation OFF | Activation switch + gates | Confirm UI | **PASS** |
| Checkout unbound | Source truth | Confirm | **PASS** |
| No compliance claim | Source gates | UI review | **PASS** |

## Human Action Queue
1. Kirch: QA1 Official Setup checklist  
2. Kirch: M3/RC1 visual + browser print + Print-to-PDF + optional physical printer  
3. Kirch: Annex F operator walkthrough with watermarked demo data only  

## Non-claims
This matrix is **not** a Certificate of Accreditation, **not** a TWG system demonstration result, **not** authority to issue official invoices.
