# M8-RC1 — eAccReg Application Package Preparation (Recovery Rebuild)

**Date:** 2026-07-10  
**Base M7-RC1:** `a405b8d419896078aa51c2ba927517e20f937be2`  
**Status:** **PREPARED FOR KIRCH/LEGAL REVIEW — NOT SUBMITTED**

> Engineering package preparation only. Does **not** submit to BIR, sign, notarize, or claim accreditation.

---

## 1. Recovery branch / SHA chain (verified engineering)

| Step | Branch | Tip |
|------|--------|-----|
| M4-RC1 lifecycle runtime | `KIRCH-RMO-BIR-TRAD-M4-RC1-LIFECYCLE-COMPLETION` | `115ad23f…` |
| M5-RC1 X/Z/EJ/eSales | `KIRCH-RMO-BIR-TRAD-M5-RC1-XZ-EJ-ESALES-RUNTIME` | `0e3b21d3…` |
| M6-RC1 installer artifact validation | `KIRCH-RMO-BIR-TRAD-M6-RC1-INSTALLER-VALIDATION` | `085e353f…` |
| M7-RC1 Annex F matrix | `KIRCH-RMO-BIR-TRAD-M7-RC1-ANNEX-F-EXECUTION` | `a405b8d4…` |
| M8-RC1 package prep | `KIRCH-RMO-BIR-TRAD-M8-RC1-EACCREG-PACKAGE-PREP` | *(this tip)* |

**Archival scaffolds (do not treat as runtime complete):** old M4 `d47ec3a8…` … M8 `e35a009a…`.

**Protected:** Sandbox `1f74cd8b…`; installer `6b9c4667…`. No BIR submission.

## 2. Package inventory (engineering artifacts)

| Artifact | Location |
|----------|----------|
| Recovery ledger | `00-HANDOFF/RMO_BIR_TRAD_RECOVERY_LEDGER_2026-07-10.md` |
| M4-RC1 study + final report | `00-HANDOFF/RMO_BIR_TRAD_M4_RC1_*` |
| M5-RC1 study + final report | `00-HANDOFF/RMO_BIR_TRAD_M5_RC1_*` + M5 study |
| M6-RC1 installer validation | `00-HANDOFF/RMO_BIR_TRAD_M6_RC1_*` |
| M7-RC1 Annex F | `00-HANDOFF/RMO_BIR_TRAD_M7_RC1_INTERNAL_ANNEX_F_EXECUTION.md` |
| M1–M3 / RC1–RC2 prior program | `00-HANDOFF/RMO_BIR_TRAD_M1_*` … `M3_RC2_*` |
| Manual output checklist | `00-HANDOFF/RMO_BIR_TRAD_M3_MANUAL_OUTPUT_ACCEPTANCE.md` (if present) |
| Source register | `00-HANDOFF/RMO_BIR_TRAD_M1_OFFICIAL_SOURCE_REGISTER.md` |
| CoreSmoke gates | `tools/Salryn.Tools.CoreSmoke/Program.cs` (`rmo-bir-trad-*`) |

## 3. Verified automated capabilities (basis of package)

| Capability | Gate | Runtime verified |
|------------|------|------------------|
| Lifecycle reprint/void/refund ops | `rmo-bir-trad-document-lifecycle-runtime` | Yes |
| X/Z + EJ plain-text + eSales draft | `rmo-bir-trad-xz-ej-esales-runtime` | Yes (BIR eSales schema unconfirmed) |
| Installer MSI integrity | `rmo-bir-trad-installer-validation-runtime` | Yes (physical install NOT EXECUTED) |
| Annex F honesty matrix | `rmo-bir-trad-annex-f` | Yes (manual NOT EXECUTED) |
| Tax spine / atomic / invoice / RC1–RC2 | `rmo-bir-trad-*` prior gates | Yes (prior program) |

## 4. eAccReg documentary checklist mapping

| Requirement class | Engineering status | Owner |
|-------------------|--------------------|-------|
| Software functional description | Ready (recovery reports) | Kirch review |
| System architecture / flow | Partial — locks + handoffs | Kirch to polish |
| User/operator manuals | Partial — checklists | Kirch |
| Test reports / CoreSmoke | Ready (re-runnable) | Kirch |
| Sample VAT/Non-VAT outputs | Renderers ready; **manual print pending** | Kirch |
| Annex F internal rehearsal | Matrix ready; **manual demo pending** | Kirch |
| Applicant legal identity | **Missing** | Kirch/legal |
| SEC/DTI docs | **Missing** | Kirch/legal |
| Notarized affidavits | **Missing** | Kirch/legal |
| Portal account + fees | **Missing** | Kirch |
| Signatures | **Missing** | Kirch/notary |
| Portal upload | **Not performed** | Kirch after authorization |

## 5. Human Action Queue (submission blockers)

1. QA1 Official Setup manual UI checklist.  
2. M3/RC1 visual + HTML/thermal download + browser print + Print-to-PDF (+ physical printer if available).  
3. Operator Annex F walkthrough with watermarked demo data only.  
4. Fill applicant legal identity and corporate/BIR docs.  
5. Kirch **explicit written authorization** to submit eAccReg.  
6. Only then: portal filing by authorized person — **outside engineering**.

## 6. Explicit non-claims

- Package is **not submitted**.  
- Software is **not** BIR accredited / certified / PTU-approved.  
- Internal Annex F is **not** a TWG demonstration.  
- Traditional eSales draft is **not** a confirmed BIR transmission schema (**BIR schema unconfirmed**).  
- Production activation remains **OFF**.  
- Physical install is **not** verified.

## 7. Recommended next external action (Kirch only)

Review this package, complete Human Action Queue items 1–4, then issue explicit authorization for eAccReg submission. Engineering must not file without that authorization.
