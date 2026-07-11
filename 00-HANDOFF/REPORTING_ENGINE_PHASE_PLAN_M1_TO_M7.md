# Reporting Engine Phase Plan M1 to M7

Prepared: 2026-07-11

Repository: `Kirch-Nairu/Salryn`

Primary reporting direction: free, native, Salryn-owned PDF/reporting output engine.

Crystal status: optional isolated compatibility worker only, disabled by default.

## Global boundaries for all phases

Preserve:

- M5 canonical reporting projection.
- PRE-CRYSTAL dataset contracts.
- QA1 server-owned dataset generation and caps.
- Content/envelope hash semantics.
- Renderer-neutral contracts.
- Crystal worker boundary as optional compatibility parking.

Forbidden globally unless explicitly approved by a later branch:

- Rewriting RMO/M5 accounting/reporting projection logic.
- Enabling production official posting.
- Enabling eSales transmission.
- Adding SAP packages or Crystal binaries.
- Adding `.rpt` files.
- Adding arbitrary SQL or template upload paths.
- Adding printer logic.
- Touching installer packaging.
- Claiming PDF proof before a local artifact exists.
- Claiming licensing/legal approval without owner confirmation.

## M1 — Strategy Revision / Free Primary Engine Decision

### Goal

Revise the reporting engine strategy before runtime investment begins. Make free/native/PDF-first output the primary path and park Crystal as optional compatibility only.

### Allowed scope

- Documentation-only branch.
- Strategy decision record.
- Phase planning.
- Repo-backed explanation of why previous Crystal work remains useful.
- Candidate naming for PDFsharp/MigraDoc or equivalent free .NET-native PDF engine.

### Forbidden scope

- NuGet package additions.
- Renderer implementation.
- PDF generation.
- Crystal code.
- Crystal runtime setup.
- `.rpt` templates.
- Installer work.
- Source code changes.

### Expected files/components

- `00-HANDOFF/REPORTING_ENGINE_STRATEGY_REVISION_M1.md`
- `00-HANDOFF/REPORTING_ENGINE_PHASE_PLAN_M1_TO_M7.md`
- `00-HANDOFF/FREE_NATIVE_PDF_ENGINE_DECISION_RECORD.md`

### Required gates

- Branch from exact base SHA.
- Docs-only diff.
- Existing build/CoreSmoke/web build remain expected for Codex verification.

### Stopping conditions

- Any need to alter source code.
- Any unclear branch/base truth.
- Any request to add runtime package or produce PDF proof.

## M2 — PDFsharp/MigraDoc Package Probe

### Goal

Probe whether PDFsharp/MigraDoc, or an equivalent free .NET-native PDF engine, can be restored and built cleanly in Salryn's current solution without destabilizing existing gates.

### Allowed scope

- Minimal package restore/build probe.
- License review note.
- Small proof-only project or isolated adapter shell if needed.
- No business report output yet.
- No official-looking PDF.

### Forbidden scope

- Production renderer implementation.
- UI exposure.
- Printer logic.
- Installer changes.
- Crystal runtime work.
- Report layout expansion.
- M5/RMO projection edits.
- Any claim of release readiness.

### Expected files/components

Potential files only if M2 proceeds after explicit approval:

- A small renderer-probe handoff document.
- Possibly a temporary/probe project or package reference if allowed.
- Focused smoke check proving package reference policy, not business rendering.

### Required gates

- `dotnet restore`
- `dotnet build Salryn.sln`
- Existing PRE-CRYSTAL and M5 gates.
- Full CoreSmoke.
- Web build if web files are touched.
- License note captured in handoff.

### Stopping conditions

- Package incompatible with target framework.
- License unclear or unacceptable.
- Restore requires private feeds or brittle manual setup.
- Package introduces platform/runtime installer risk similar to Crystal.
- Build cannot be stabilized without broad changes.

## M3 — Native PDF Renderer Skeleton

### Goal

Introduce a renderer skeleton that consumes existing server-owned report datasets and produces fail-closed results until a controlled proof is added.

### Allowed scope

- Renderer abstraction implementation shell.
- PDF output-kind policy reuse.
- Artifact metadata model reuse.
- Dataset-to-layout mapping interfaces.
- Fail-closed unavailable/unsupported responses.
- Focused tests for boundaries.

### Forbidden scope

- Official production PDFs.
- Printer logic.
- Installer changes.
- Arbitrary templates.
- Direct SQL.
- UI-side accounting calculations.
- Crystal code.

### Expected files/components

Potential files if M3 proceeds:

- `src/Salryn.Infrastructure/Reports/NativePdfReportRenderer.cs`
- `src/Salryn.Core/Services/Reports/NativePdf...` contracts if necessary
- focused smoke/test file for native renderer skeleton
- updated handoff report

### Required gates

- Build.
- Focused native renderer skeleton gate.
- PRE-CRYSTAL gate.
- M5-RC2 gate.
- Full CoreSmoke.

### Stopping conditions

- Renderer needs accounting formulas outside the canonical projection.
- Renderer needs direct database reads.
- Artifact metadata cannot be made deterministic enough.
- Output policy requires caller filesystem paths.

## M4 — First Controlled PDF Proof

### Goal

Generate one controlled PDF artifact from one allow-listed report dataset using the native engine.

### Allowed scope

- One report only.
- One allow-listed output kind: PDF.
- Controlled output root.
- Artifact SHA-256 and metadata.
- Dataset content/envelope hash carried into metadata.
- Local proof gated by Codex/Sol.

### Forbidden scope

- Multiple report expansion.
- Printer logic.
- Installer changes.
- Official/BIR compliance claim.
- eSales transmission.
- Production official posting activation.
- Arbitrary templates or caller paths.
- Crystal runtime work.

### Expected files/components

Potential files if M4 proceeds:

- First layout binder for one report kind.
- Native PDF artifact writer.
- artifact metadata checks.
- focused PDF proof smoke gate.
- proof handoff with hash and exact command output.

### Required gates

- Build.
- Focused M4 PDF proof gate.
- PRE-CRYSTAL gate.
- M5-RC2 gate.
- Full CoreSmoke.
- File hash evidence from local run.

### Stopping conditions

- PDF cannot be produced deterministically enough.
- Layout requires unsafe source data.
- Artifact storage policy is not approved.
- Output location cannot be controlled safely.

## M5 — Report Layout Expansion

### Goal

Expand native PDF coverage across prioritized P0/P1 reports after the first proof is stable.

### Allowed scope

- Additional layouts using existing report datasets.
- Shared layout primitives.
- Header/footer/page-number conventions.
- Table formatting.
- Long report pagination.
- Dataset-driven totals only.

### Forbidden scope

- New accounting formulas.
- Direct database report reads.
- Unbounded report generation.
- Printer logic.
- Installer changes.
- Crystal runtime work unless separately approved.
- Compliance claims.

### Expected files/components

Potential files if M5 proceeds:

- layout components/primitives.
- report-specific native layout binders.
- expanded layout tests.
- updated report catalog documentation.

### Required gates

- Build.
- Focused layout expansion gate.
- Existing report spine gates.
- Full CoreSmoke.
- Web build if UI/preview is touched.

### Stopping conditions

- Any report requires a source boundary that is not locked.
- Pagination breaks determinism or produces unacceptable artifacts.
- Layout expansion starts to duplicate M5 totals.

## M6 — Artifact Storage / Preview / Export Hardening

### Goal

Harden how generated artifacts are stored, previewed, exported, cleaned up, and audited.

### Allowed scope

- Controlled artifact root policy.
- Filename policy.
- SHA-256 metadata.
- Retention and cleanup policy.
- Preview/download endpoint hardening.
- Audit records if a safe audit source exists.

### Forbidden scope

- Caller filesystem paths.
- Open directory browsing.
- Printer logic.
- Installer changes.
- Crystal runtime implementation.
- Unbounded artifact retention.
- eSales or official posting activation.

### Expected files/components

Potential files if M6 proceeds:

- artifact storage policy service.
- artifact metadata persistence if approved.
- preview/export endpoint hardening.
- cleanup tests.

### Required gates

- Build.
- Artifact storage focused gate.
- PRE-CRYSTAL/native PDF gates.
- Full CoreSmoke.
- Web build if preview UI is touched.

### Stopping conditions

- Storage policy would expose arbitrary paths.
- Cleanup cannot be made safe.
- Export path could leak unapproved artifacts.
- Audit trail source is not ready.

## M7 — Release Readiness / Optional Crystal Parking

### Goal

Prepare native reporting for product release and explicitly decide whether Crystal remains parked or needs a separate compatibility lane.

### Allowed scope

- Release readiness checklist.
- Documentation cleanup.
- Gate matrix.
- Known limitations.
- Optional Crystal parking review.
- No Crystal runtime implementation unless a separate authorized lane is opened.

### Forbidden scope

- Last-minute renderer rewrites.
- New package swaps without proof.
- Installer changes without release-engineering scope.
- Printer logic without proof.
- Crystal runtime work inside native release branch.
- Legal/BIR/SAP claims.

### Expected files/components

Potential files if M7 proceeds:

- release readiness report.
- native reporting gate summary.
- optional Crystal parking memo update.
- operator limitations note.

### Required gates

- Build.
- Native reporting focused gates.
- PRE-CRYSTAL gate.
- M5-RC2 gate.
- Full CoreSmoke.
- Web build.
- Manual artifact review by Kirch/project owner.

### Stopping conditions

- Any artifact proof missing.
- Any licensing uncertainty for native PDF engine.
- Installer/deployment story not ready.
- Report outputs are not acceptable for operator use.

## Next branch rule

The next implementation branch after M1 should be M2 package probe only. It must not jump straight to report rendering or PDF proof.

A safe M2 branch name would be:

`KIRCH-REPORTS-FREE-PRIMARY-M2-PDFSHARP-MIGRADOC-PACKAGE-PROBE`
