# V2 Crystal Reporting Strategy

**Branch:** `V2`  
**Lane:** Crystal / Output Direction  
**Status:** PLANNING ARTIFACT ONLY — Strategy and integration approach for review. Not implementation. Crystal Reports runtime decisions remain engineering tasks.

**Context**  
Current V1 reports (per `REPORTS_LOCK.md`) are internal management-oriented (Daily/Monthly Sales, Low Stock, Void/Refund, Shift Close, etc.) delivered via simple PDF/CSV. Architecture future considerations flag BIR-oriented compliance workflow for later versions. V2 planning brings forward formal, high-fidelity output capability using Crystal Reports to support both enhanced internal reporting and official/BIR-aligned documents.

**Goals for V2**  
- Deliver professional, printable, standardized outputs suitable for store owners and potential official use.  
- Maintain clean separation: reporting logic and Crystal integration in Infrastructure layer.  
- Provide traceability (who generated what, when, with what parameters).  
- Support parameterization, filtering, and export (PDF primary; others as needed).  
- Align with existing ReportService design while introducing Crystal as the layout engine for complex/official reports.

**Scope Boundary**  
- Planning and strategy only.  
- Does not include React or any frontend UI implementation. Any future web consumption would use exported files or service calls.  
- Current stack remains C# WinForms + SQLite; Crystal runtime integration is a backend/Infrastructure concern.

---

## 1. Recommended Reporting Architecture for V2

**Layer Placement**  
- **Core**: Report request models, parameter objects, domain-specific read models if needed (e.g., `OfficialReceiptData`, `BIRSummaryData`). Business rules for what constitutes a valid official output.  
- **Infrastructure**:  
  - Crystal Reports engine wrapper / adapter (`CrystalReportGenerator` or similar).  
  - Report template management ( .rpt files or embedded).  
  - Data providers / datasets for Crystal (strongly-typed or ADO.NET).  
  - Storage of generated outputs with metadata (generation log, hash, user, parameters).  
  - Integration with existing `ReportService` interface (extend or compose).  
- **WinForms App**: Thin presenter/viewmodel that requests reports via service and handles file save/print/preview. No Crystal knowledge in UI layer.

**Data Access Strategy**  
- Prefer existing read repositories and read models where sufficient.  
- For complex official reports, create dedicated read-only projections or SQL views optimized for reporting (avoids loading full entity graphs).  
- Snapshot data at generation time for historical accuracy (especially important for official outputs).

---

## 2. Report Categories & Prioritization

**Internal / Management (enhance V1)**  
- Daily & Monthly Sales (add more breakdowns, cashier performance).  
- Inventory & Low Stock.  
- Shift Close & Cash Accountability.  
- Product Performance.  

**Official / BIR-Aligned (new in V2)**  
- Official Receipt / Sales Invoice (parameterized by sale or batch; includes required BIR fields, control number, VAT details).  
- Daily/Monthly Sales Summary for tax reporting.  
- VAT or Withholding breakdown reports (if applicable).  
- Audit Trail Export (filtered, signed or hashed).  
- BIR Audit Package (zip of selected transactions + summaries in prescribed format).

**Delivery & Security**  
- Primary: PDF export via Crystal (high layout fidelity, printable).  
- Optional: Direct print to thermal/network printer for receipts.  
- All official generations logged via audit system (who, what parameters, output file hash, timestamp).  
- Consider filename convention with embedded date/control info and storage in `exports/official/` subdirectory.  
- Optional future: digital signature or visible security features on PDF.

---

## 3. Crystal Integration Patterns (Directional)

- Use Crystal Reports for .NET runtime (CrystalDecisions assemblies).  
- Template design: Keep templates maintainable; use subreports or multiple sections for complex layouts (header with store info, line items, totals, tax, footer with terms).  
- Parameter passing: Strongly-typed report parameters or dataset binding.  
- Performance: Push filtering and aggregation to database where possible; Crystal for final formatting only.  
- Versioning: Store report templates alongside code or in configurable path; document template changes.  
- Error handling: Graceful fallback if Crystal runtime missing or report fails (log + user-friendly message).

**Migration from V1 PDF/CSV**  
- Keep simple PDF/CSV paths for lightweight internal reports.  
- Route complex or official reports through Crystal path.  
- Eventually deprecate or keep simple exports as secondary option.

---

## 4. Open Engineering Questions

- Exact Crystal Reports version / runtime distribution model for client installs.  
- Whether to embed templates as resources or load from filesystem/config.  
- Required BIR-specific layout elements and validation rules for official documents.  
- Performance testing for large date-range reports.  
- Integration testing with existing checkout flow (sale complete → optional official receipt generation).

**This strategy is planning input only. Detailed design, template creation, and integration code are separate engineering work.**