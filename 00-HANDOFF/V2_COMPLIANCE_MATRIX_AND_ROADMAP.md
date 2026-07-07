# V2 Compliance Matrix & Roadmap Sequencing

**Branch:** `V2`  
**Lane:** RMO/BIR Planning | Roadmap Sequencing  
**Status:** PLANNING ARTIFACT ONLY — For review, gap analysis, and sequencing. Not implementation. Not certification or verified compliance.

**Purpose**  
Establish a living compliance requirements matrix for Salryn V2 focused on BIR/RMO obligations relevant to a retail POS (transaction integrity, official outputs, auditability, data preservation). Derive initial roadmap sequencing from the matrix.

**Scope Boundary**  
- Planning only.  
- Explicitly excludes React/frontend implementation details (any future web layer would consume via defined service boundaries or exports).  
- Aligns with and extends existing `REPORTS_LOCK.md` (internal reports) and `ARCHITECTURE_LOCK.md` (layered C# WinForms + SQLite).  
- Future V2 goal: support official BIR-oriented outputs and controls toward accreditation paths noted in architecture future considerations.

---

## 1. Compliance Requirements Matrix (Initial Draft)

| ID | Source / RMO Reference (to be confirmed) | Requirement Area | Description | Current V1 State | V2 Proposed Control / Feature | Priority | Suggested Phase | Notes / Evidence Needs |
|----|------------------------------------------|------------------|-------------|------------------|-------------------------------|----------|-----------------|------------------------|
| C-01 | BIR sales recording & preservation rules (general) | Transaction Integrity & Non-Repudiation | Completed sales must be immutable; voids/refunds traceable with reason and approver. | Strong: SaleWriteRepository + transaction boundaries; voids create new records. | Enhance with cryptographic hash chain or signed audit entries for critical sale events; immutable receipt snapshots. | High | V2.1 Foundation | Build on existing Sale + StockMovement patterns. |
| C-02 | Audit trail & accountability (RMO-aligned logging) | Audit Logging & User Accountability | All material actions (sales, voids, adjustments, logins, report generation) logged with user, timestamp, before/after where relevant. | Partial: AuditService planned in architecture; some smoke tests exist. | Dedicated immutable Audit Log repository + service with retention policy hooks. | High | V2.1 | Integrate with existing services (PosCheckoutService, InventoryService). |
| C-03 | Official receipt / invoice generation | Official Output Generation | Capability to produce BIR-formatted or accredited official receipts/invoices with required fields, security features, and archival. | Internal receipt text + PDF/CSV reports only. Tax boundary noted: do not label as official tax reports in V1. | Introduce Crystal Reports for high-fidelity official outputs; add BIR metadata fields (e.g., taxpayer info, VAT breakdown, control numbers). | High | V2.2 Reporting | Extends REPORTS_LOCK; new Crystal adapter in Infrastructure. |
| C-04 | Data retention & BIR audit retrieval | Retention & Retrieval | Configurable retention periods; efficient search/export of historical transactions for BIR audits. | Basic search in repositories; no long-term policy enforcement. | Retention policy service + scheduled archival/export jobs; indexed read models for fast BIR query patterns. | Medium | V2.3 | Leverage existing read repositories. |
| C-05 | Access control & RBAC for sensitive operations | Authorization & Segregation | Role-based permissions for voids, adjustments, report generation, and official output approval. | AuthService + permission checks exist in design. | Extend permission model with "CanGenerateOfficialOutput", "CanApproveVoid" etc.; audit permission checks. | High | V2.1 | Align with existing HasPermission patterns. |
| C-06 | Report integrity & non-tampering (for submitted outputs) | Reporting Controls | Generated official reports/exports must be traceable, versioned, and protected from post-generation alteration. | Simple PDF/CSV exports. | Crystal report generation with embedded metadata, hash, or digital signature option; log report generation events. | Medium | V2.2 | Part of Crystal strategy. |

> **Note:** Specific RMO numbers, sections, and exact BIR accreditation requirements to be populated from current BIR issuances (e.g., RMOs on e-receipts, sales recording systems, data preservation). This matrix is a starting template for gap analysis.

---

## 2. Roadmap Sequencing (Proposed High-Level)

**Guiding Principles**  
- Build on V1 strengths (repository foundations, transaction safety, Result pattern, value objects).  
- Introduce compliance controls with minimal disruption to existing checkout/inventory flows.  
- Reporting (Crystal) as a parallel workstream that can deliver value early for internal + official outputs.  
- Keep architecture layers clean: Core owns rules, Infrastructure owns persistence + Crystal integration.

**Suggested Phasing (V2)**

**V2 Phase 1 — Compliance Foundation (Audit, Integrity, RBAC)**  
- Implement enhanced immutable audit logging (C-02).  
- Strengthen transaction non-repudiation hooks (C-01).  
- Extend AuthService permissions for compliance-sensitive actions (C-05).  
- Define retention policy interfaces.  
- *Dependencies:* Existing SaleWriteRepository, PosCheckoutService, Audit patterns from tools/ smoke checks.

**V2 Phase 2 — Crystal Reporting Layer & Official Outputs**  
- Introduce Crystal Reports runtime integration and design standards (see V2_CRYSTAL_REPORTING_STRATEGY.md).  
- Add BIR-relevant fields and official receipt/invoice templates (C-03, C-06).  
- Create dedicated reporting read models or views if needed for performance.  
- Log all official report generations.  
- *Dependencies:* Phase 1 audit foundation; REPORTS_LOCK extension.

**V2 Phase 3 — Retention, Retrieval & Audit Readiness**  
- Retention enforcement + export tooling for BIR audit packages (C-04).  
- Optimized query paths for historical data retrieval.  
- Compliance dashboard or admin tooling for retention status (internal).  
- *Dependencies:* Phase 1 + 2.

**Sequencing Rationale**  
Audit & integrity first (risk reduction). Crystal reporting second (delivers visible official-output capability aligned with architecture future path). Retention last (builds on stable data model).

---

## 3. Next Steps for This Artifact

1. Populate specific RMO references and exact requirements with BIR documentation.  
2. Map each row to concrete code locations (e.g., which service/repo to extend).  
3. Review with stakeholders for priority adjustments.  
4. Feed into detailed engineering tasks per phase.

**This artifact is planning coordination only. All items require engineering design and implementation in subsequent work.**