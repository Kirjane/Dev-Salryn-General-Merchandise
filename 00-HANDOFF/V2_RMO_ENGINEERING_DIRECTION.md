# V2 RMO Engineering Direction

**Branch:** `V2`  
**Lane:** RMO/BIR Planning  
**Status:** PLANNING ARTIFACT ONLY — Engineering guidelines and control patterns for consideration. Not implementation specs. Not certification.

**Context**  
Salryn V2 planning accelerates toward BIR-oriented compliance capabilities (building on architecture future considerations for V4 BIR workflow). This document provides directional engineering guidance for controls typically addressed in relevant Revenue Memorandum Orders for retail POS systems: transaction recording, data integrity, auditability, official documentation, and accountability.

**Scope**  
- Focus on "how to engineer" within the existing layered architecture (Core + Infrastructure).  
- Leverage and extend current patterns: Result<T>, value objects (Money, Quantity, ReceiptNumber), repository separation (read/write), service boundaries, and transaction usage.  
- Explicitly separate from any React or external frontend implementation.

---

## 1. Core Engineering Principles for RMO Alignment

1. **Immutability by Default for Critical Records**  
   - Completed sales, stock movements, and official outputs must never be mutated in place.  
   - Voids, adjustments, and corrections create new compensating records with full traceability (already strong in V1 design — reinforce this).

2. **Comprehensive, Tamper-Evident Audit Logging**  
   - Every material state change and user action that affects financial or inventory integrity is logged with: actor, timestamp, action type, entity ID, before/after snapshot (or diff), and reason where applicable.  
   - Consider append-only storage or hash-chaining for high-assurance scenarios.  
   - Logs must be queryable by date range, user, entity, and action type.

3. **Transaction Atomicity & Consistency**  
   - All financial and inventory operations wrapped in database transactions (existing pattern — do not bypass).  
   - Failure in any step (e.g., sale + stock movement + audit log) rolls back completely.

4. **Least Privilege & Segregation of Duties**  
   - Extend existing AuthService permission model with fine-grained keys for compliance-sensitive operations (void approval, official report generation, retention override, etc.).  
   - Log all permission checks and denials.

5. **Data Retention & Controlled Destruction**  
   - Implement configurable retention policies (e.g., minimum years for sales data).  
   - Provide admin tooling for legal hold and controlled purge after retention period + approval workflow.  
   - Exports for BIR audit must be reproducible from archived data.

6. **Official Output Controls**  
   - Generation of any "official" or BIR-submissible artifact must be explicitly authorized, logged, versioned, and stored with generation metadata (who, when, parameters, hash of content).  
   - Prefer Crystal Reports for layout fidelity and standardization of official documents.

---

## 2. Recommended Control Implementation Patterns

**Audit Logging Extension**  
- New or enhanced `IAuditLogWriteRepository` / `AuditLog` model in Core.  
- `AuditService` (or extend existing) responsible for structured logging.  
- Infrastructure implementation uses dedicated audit table or append-only mechanism.  
- Hook calls from all major services (PosCheckoutService, InventoryService, future OfficialOutputService).

**Official Receipt / Invoice Path**  
- Introduce `OfficialDocumentService` or extend ReportService with Crystal-specific methods.  
- Store generated official documents (PDF + metadata) in a controlled exports/official/ folder with naming convention that includes control number or hash.  
- Link generated document back to originating Sale or batch.

**Retention & Export**  
- `RetentionPolicyService` + background job (or scheduled task) for archival.  
- Read-model projections optimized for common BIR audit queries (e.g., sales by TIN, by period, with VAT breakdown).  
- Export formats: PDF (Crystal), structured XML/JSON if required by future e-invoicing RMOs, CSV for analysis.

**Security & Integrity Helpers (Infrastructure)**  
- Consider adding helper for row-level hashing or document signing if specific RMO demands non-repudiation stronger than database constraints.  
- Use existing Pbkdf2PasswordHasher patterns as reference for any new crypto needs.

---

## 3. Integration with Existing Codebase

- **Do not** duplicate logic already in `PosCheckoutDraftTransactionBuilder`, `PosCheckoutService`, or write repositories.  
- **Extend** via new services in `Salryn.Core/Services` and new repositories in `Salryn.Infrastructure/Data/Repositories`.  
- Keep WinForms UI strictly calling services; no direct compliance logic in forms.  
- Reporting/Crystal layer lives in Infrastructure (parallel to Printing).

---

## 4. Open Items for Engineering Refinement

- Exact RMO citations and mandatory fields for official outputs.  
- Required data elements for BIR audit packages (TIN, addresses, VAT details, etc.).  
- Whether digital signature or QR control codes are needed on official documents.  
- Performance impact of additional logging on high-volume checkout.  
- Backup/restore implications for compliance data (already strong in architecture).

**All recommendations are directional planning input. Concrete design and code changes will follow separate engineering tasks.**