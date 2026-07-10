# SALRYN TRADITIONAL CRM/POS PROGRAM FINAL REPORT

**Date:** 2026-07-10  
**Tip branch at M8 prep:** `KIRCH-RMO-BIR-TRAD-M8-EACCREG-APPLICATION-PACKAGE-PREP`  

> Controllable engineering outcome. **Not** BIR accreditation.

---

## 1. Branch / SHA chain (program)

| Step | Branch | Tip (at push time) |
|------|--------|--------------------|
| QA1 | `KIRCH-RMO-BIR-QA1-REAL-MACHINE-DB-UPGRADE-BACKUP-RESTORE` | `ef36a3f0…` |
| M1 | `KIRCH-RMO-BIR-TRAD-M1-TAXPAYER-MODE-AND-INVOICE-POLICY-SPINE` | `121b7838…` |
| M2 | `KIRCH-RMO-BIR-TRAD-M2-ATOMIC-OFFICIAL-POSTING` | `fa90549d…` |
| M3 | `KIRCH-RMO-BIR-TRAD-M3-VAT-NONVAT-INVOICE-OUTPUT` | `e465770d…` |
| M3-RC1 | `KIRCH-RMO-BIR-TRAD-M3-RC1-INVOICE-OUTPUT-DELIVERY-CLOSEOUT` | `b699fcab…` |
| M3-RC2 | `KIRCH-RMO-BIR-TRAD-M3-RC2-SNAPSHOT-CAPTURE-AND-WORDING-CLOSEOUT` | `d7d5224a…` |
| M4 | `KIRCH-RMO-BIR-TRAD-M4-DOCUMENT-LIFECYCLE` | `d47ec3a8…` |
| M5 | `KIRCH-RMO-BIR-TRAD-M5-XZ-EJ-ESALES` | `fef77ad2…` |
| M6 | `KIRCH-RMO-BIR-TRAD-M6-INSTALLER-DEMO-INTEGRATION` | `a9bc24e9…` |
| M7 | `KIRCH-RMO-BIR-TRAD-M7-INTERNAL-ANNEX-F-DEMONSTRATION` | `30e335b3…` |
| M8 | `KIRCH-RMO-BIR-TRAD-M8-EACCREG-APPLICATION-PACKAGE-PREP` | *(this branch tip after push)* |

## 2. Sandbox / installer

| Ref | Status |
|-----|--------|
| `KIRCH-SANDBOX` | **Untouched** (`1f74cd8b…`) |
| `KIRCH-INSTALLER-M1` | **Untouched** (`6b9c4667…`); M6 read-only inventory only |

## 3–8. Capability summaries

| Area | Status |
|------|--------|
| VAT/non-VAT policy spine | **Implemented + gated** |
| Atomic posting | **Implemented, activation OFF** |
| Invoice projection/download/print-view | **Implemented; manual print pending** |
| Buyer/statutory snapshot capture | **RC2 wired through draft builder + V2 schema** |
| Lifecycle reprint/void/refund events | **M4 host facade + EJ append-only** |
| X/Z engines | **Present**; operator demo pending |
| Traditional eSales | **Internal draft export**; BIR schema **unconfirmed** |
| Installer | **Inventory validated**; physical install **NOT EXECUTED** |
| Annex F internal matrix | **Documented**; manual rows **NOT EXECUTED** |
| eAccReg package | **Prepared for review**; **not submitted** |

## 9. Annex F

See `RMO_BIR_TRAD_M7_INTERNAL_ANNEX_F_DEMONSTRATION.md`. Engineering rows partially automated; manual operator rows pending Kirch.

## 10. Application package inventory

See `RMO_BIR_TRAD_M8_EACCREG_APPLICATION_PACKAGE_PREP.md`.

## 11. Human Action Queue

1. QA1 Official Setup manual checklist  
2. Invoice visual + browser print + Print-to-PDF (+ physical if available)  
3. Annex F operator walkthrough (watermarked demo data only)  
4. Applicant legal docs + signatures/notarization  
5. **Explicit Kirch authorization** before any portal submission  

## 12. Remaining applicant/legal items

TIN/legal name, SEC/DTI papers, affidavits, RDO/portal credentials, fees, sworn statements — **Kirch/legal only**.

## 13. Gate summary

Automated CoreSmoke gates added across M1–M7 (`rmo-bir-trad-*`). Full suite green at each milestone push (re-run on M8 tip for closeout).

## 14. Known limitations

- Production activation OFF; checkout not bound to official posting  
- Adjustment **series allocation** not productized (events only)  
- Grand-total **reset** not implemented  
- BIR eSales **authoritative schema** not productized  
- Physical printer / install evidence not observed by CLI  
- EIS out of scope  

## 15. Honest external status

| State | Value |
|-------|-------|
| Implemented | Yes (engineering program) |
| Locally verified (automated) | Yes |
| Manually verified | **Partial / pending Kirch** |
| Application-ready | **Pending Human Action Queue** |
| Submitted | **No** |
| BIR acknowledged | **No** |
| TWG demonstrated | **No** |
| Accredited/approved | **No** |

## 16. Next action requiring Kirch authority

Complete Human Action Queue items 1–4, review M8 package, then **explicitly authorize** eAccReg filing. Engineering must not submit.

---

**ENGINEERING COMPLETE — MANUAL/APPLICANT EVIDENCE STILL REQUIRED BEFORE APPLICATION READINESS;**
