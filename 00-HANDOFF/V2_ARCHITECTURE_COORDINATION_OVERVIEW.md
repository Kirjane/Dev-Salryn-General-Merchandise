# V2 Architecture Coordination Overview

**Branch:** `V2`  
**Lane:** Architecture Coordination  
**Status:** PLANNING ARTIFACT ONLY — High-level coordination views and integration guidance. Not implementation. Not detailed design documents.

**Purpose**  
Provide coordination direction for V2 additions (compliance controls, RMO-aligned engineering, Crystal-based reporting) while preserving and extending the existing locked architecture (`ARCHITECTURE_LOCK.md`). Ensure clean layering, explicit boundaries, and separation from any React/frontend scope.

**Current Baseline (V1)**  
- Layered: WinForms App → Core (Models, ValueObjects, Services, BusinessRules) → Infrastructure (Data/Repositories, Migrations, Printing, Reports, Security).  
- Strong emphasis on transaction safety, immutability of completed records, Result pattern, and repository read/write separation.  
- Reports currently internal (PDF/CSV via simple generation).  
- Future path already notes BIR compliance workflow in later versions.

---

## 1. V2 Coordination Principles

1. **Extend, Do Not Duplicate**  
   Leverage existing services (PosCheckoutService, InventoryService, ReportService, Audit patterns) and repositories. Add new services/repositories only where genuinely new responsibility appears (e.g., OfficialDocumentService, RetentionPolicyService).

2. **Layer Discipline**  
   - Core owns compliance rules, official output validation, retention policies, and domain models for new concepts.  
   - Infrastructure owns persistence (new tables for audit/official docs if needed), Crystal runtime integration, file storage of generated outputs, and low-level data access.  
   - WinForms App remains thin: orchestrates UI flow and calls services; never contains compliance or reporting logic.

3. **Explicit Frontend Separation**  
   Any future React or web frontend is out of scope for V2 planning. If needed later, it would interact via:  
   - Service method calls (if exposing API layer)  
   - Exported files (PDF, structured data)  
   - Read models or query endpoints  
   Planning artifacts will define service contracts and data shapes only — no React code or UI components.

4. **Reporting as First-Class Vertical**  
   Crystal integration treated as a distinct capability in Infrastructure (alongside Printing and Backup). Report generation becomes an auditable operation.

5. **Audit & Compliance as Cross-Cutting**  
   Audit logging hooks into all major services. Compliance concerns (integrity, authorization, retention) influence service and repository design but do not leak into UI.

---

## 2. Proposed V2 Component Additions (High-Level)

**New / Extended in Core**  
- `OfficialDocument` concepts or request models  
- Enhanced `AuditLog` model and logging interfaces  
- `RetentionPolicy` and related rules  
- Permission extensions in Auth domain  
- Report parameter and result models

**New / Extended in Infrastructure**  
- Crystal Reports adapter / generator  
- Dedicated tables or storage for audit logs and official generated documents (with metadata)  
- Retention enforcement jobs or utilities  
- Possibly new read repositories or projections optimized for compliance queries

**Coordination with Existing**  
- `ReportService` extended or composed with Crystal path.  
- `PosCheckoutService` and checkout flow can optionally trigger official document generation post-sale.  
- Existing smoke test and compile check patterns in `tools/` and `tests/` can be extended for new compliance behaviors.

---

## 3. Data Flow Sketch (Textual)

Checkout Complete → PosCheckoutService.CompleteSaleAsync(...) → persists Sale + Items + StockMovements (transaction) → optional call to OfficialDocumentService.GenerateOfficialReceipt(...) → Crystal generation → store PDF + metadata → AuditService.Log(ReportGenerated)

Report Request (Admin) → ReportService.BuildXXXReport(...) → data from read repositories or projections → Crystal or simple PDF path → Audit log entry

Audit Query → AuditService.Search(...) → read from audit store

All paths respect existing transaction and Result patterns.

---

## 4. Risks & Mitigations (Planning View)

- **Scope Creep into Frontend**: Mitigated by explicit boundary statements in every planning artifact and strict layer rules.  
- **Over-engineering early**: Start with audit logging + Crystal foundation; defer advanced retention/crypto until requirements clarified.  
- **Performance on reporting**: Use read-optimized paths and snapshot data.  
- **Client deployment (Crystal runtime)**: Addressed in engineering phase; plan distribution or licensing checks.

---

## 5. Alignment with Existing Locks

- Fully consistent with `ARCHITECTURE_LOCK.md` layered model and engineering rules.  
- Extends `REPORTS_LOCK.md` by introducing official/BIR-aligned category while preserving internal report rules.  
- Builds toward the BIR workflow noted in architecture future path without jumping to V4 scope.

**This overview is coordination and planning input only. Detailed component design, interface definitions, and implementation occur in engineering workstreams.**