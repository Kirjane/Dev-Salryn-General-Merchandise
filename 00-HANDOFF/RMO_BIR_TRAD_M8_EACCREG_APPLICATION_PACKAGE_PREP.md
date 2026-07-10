# RMO-BIR TRAD-M8 — Enhanced eAccReg Application Package Preparation

**Date:** 2026-07-10  
**Base M7:** `30e335b3a42d2ef0576016e79a498702497967ad`  
**Status:** **PREPARED FOR KIRCH/LEGAL REVIEW — NOT SUBMITTED**

> Engineering package preparation only. Does **not** submit to BIR, sign, notarize, or claim accreditation.

---

## 1. Package inventory (engineering artifacts)

| Artifact | Location / notes |
|----------|------------------|
| Program ledger | `00-HANDOFF/RMO_BIR_TRADITIONAL_CRM_POS_PROGRAM_LEDGER_2026-07-10.md` |
| M1 tax/invoice policy | `00-HANDOFF/RMO_BIR_TRAD_M1_*` |
| M2 atomic posting | `00-HANDOFF/RMO_BIR_TRAD_M2_*` |
| M3 invoice output | `00-HANDOFF/RMO_BIR_TRAD_M3_*` |
| M3-RC1 delivery | `00-HANDOFF/RMO_BIR_TRAD_M3_RC1_*` |
| M3-RC2 capture | `00-HANDOFF/RMO_BIR_TRAD_M3_RC2_*` |
| M4 lifecycle | `00-HANDOFF/RMO_BIR_TRAD_M4_DOCUMENT_LIFECYCLE_STUDY.md` |
| M5 X/Z/eSales | `00-HANDOFF/RMO_BIR_TRAD_M5_XZ_EJ_ESALES_STUDY.md` |
| M6 installer | `00-HANDOFF/RMO_BIR_TRAD_M6_INSTALLER_DEMO_INTEGRATION_STUDY.md` |
| M7 Annex F matrix | `00-HANDOFF/RMO_BIR_TRAD_M7_INTERNAL_ANNEX_F_DEMONSTRATION.md` |
| Manual output checklist | `00-HANDOFF/RMO_BIR_TRAD_M3_MANUAL_OUTPUT_ACCEPTANCE.md` |
| Source register | `00-HANDOFF/RMO_BIR_TRAD_M1_OFFICIAL_SOURCE_REGISTER.md` |
| CoreSmoke gates | `tools/Salryn.Tools.CoreSmoke/Program.cs` (`rmo-bir-trad-*`) |

## 2. Product scope for first accreditation attempt (recommended)

- Traditional CRM/POS (not EIS)  
- Single-store host + controlled POS terminals  
- VAT-registered and non-VAT (percentage tax / exempt)  
- Invoice-first sales documents  
- Host-local only for official operations  
- Production official posting **activation OFF** until CoA/PTU + Kirch explicit enable  

## 3. eAccReg documentary checklist mapping (engineering-ready vs applicant-owned)

| Requirement class | Engineering status | Owner |
|-------------------|--------------------|-------|
| Software functional description | Ready (studies/reports) | Grok/Kirch review |
| System architecture / flow diagrams | Partial — architecture locks + RMO handoffs | Kirch to polish for RDO |
| User/operator manuals | Partial — handoffs + manual checklists | Kirch |
| Test reports / CoreSmoke evidence | Ready (re-runnable gates) | Grok/Kirch |
| Sample VAT/Non-VAT invoice outputs | Engineering renderers ready; **manual print evidence pending** | Kirch |
| Annex F internal rehearsal matrix | Ready document; **manual demo rows pending** | Kirch |
| Applicant legal identity (name, TIN, address) | **Missing** | Kirch/legal |
| SEC/DTI registration docs | **Missing** | Kirch/legal |
| Notarized affidavits / board resolution if required | **Missing** | Kirch/legal |
| RDO/portal account + filing fees | **Missing** | Kirch |
| Signatures / sworn statements | **Missing** | Kirch/notary |
| Portal upload / confirmation | **Not performed** | Kirch after authorization |

## 4. Human Action Queue (submission blockers)

1. Complete QA1 Official Setup manual UI checklist.  
2. Complete M3/RC1 visual + browser print + Print-to-PDF (+ physical printer if available).  
3. Run operator Annex F walkthrough with watermarked demo data only.  
4. Fill applicant legal identity and attach corporate/BIR docs.  
5. Kirch **explicit written authorization** to submit eAccReg application.  
6. Only then: portal filing by authorized person — **outside this engineering task**.

## 5. Explicit non-claims

- Package is **not submitted**.  
- Software is **not** BIR accredited / certified / PTU-approved.  
- Internal Annex F is **not** a TWG demonstration.  
- Traditional eSales draft is **not** a confirmed BIR transmission schema.  
- Production activation remains **OFF**.

## 6. Recommended next external action (Kirch only)

> Review this package, complete Human Action Queue items 1–4, then issue explicit authorization for eAccReg submission. Engineering must not file without that authorization.
