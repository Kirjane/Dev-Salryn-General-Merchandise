# Reporting Engine Strategy Revision M1

Prepared: 2026-07-11

Repository: `Kirch-Nairu/Salryn`

Base branch: `KIRCH-REPORTS-CRYSTAL-M2-RUNTIME-ENVIRONMENT-CHECKLIST`

Base SHA: `3b8761588e59b73e0b93b9b40e908e6d0fad59da`

Candidate branch: `KIRCH-REPORTS-FREE-PRIMARY-M1-STRATEGY-REVISION`

## Decision

Crystal Reports is no longer Salryn's primary reporting engine.

Salryn's primary reporting direction is now a free, native, Salryn-owned PDF/reporting output engine.

Preferred first candidate for the primary engine: **PDFsharp/MigraDoc or equivalent free .NET-native PDF engine**, pending a later package restore/build/license probe. This branch does not add the package, does not install the package, and does not claim that the candidate has passed local verification.

Crystal Reports remains available only as an optional isolated compatibility worker. It is disabled by default and should be used only when a client, accountant, external process, or legacy `.rpt` compatibility requirement specifically demands Crystal/`.rpt` output.

## Why this revision is correct now

This is the correct point to revise strategy because the project has not yet crossed any costly Crystal implementation boundary:

- No SAP packages have been added.
- No Crystal binaries have been committed.
- No `.rpt` files have been committed.
- No Crystal runtime renderer has been implemented.
- No Crystal PDF proof has been claimed.
- No printer logic has been added.
- No installer work has started for Crystal.
- No customer runtime deployment model has been promised.

The stable asset already built is not Crystal. The stable asset is the renderer-neutral reporting spine:

```text
M5 canonical projection / safe domain service
  -> versioned report dataset envelope
  -> server-owned dataset generation
  -> content/envelope hashes
  -> renderer abstraction
  -> output policy
  -> artifact metadata
```

That spine remains valid whether the renderer is PDFsharp/MigraDoc, another free .NET-native PDF engine, Crystal through an isolated worker, or a future HTML-to-PDF lane.

## Why Crystal is not primary

Crystal adds non-core risk for Salryn's current needs:

- Runtime installation risk.
- Licensing and redistribution risk.
- Platform and bitness constraints.
- Worker/installer complexity.
- Template ownership and `.rpt` governance burden.
- Long-term maintenance risk around a vendor runtime.
- Mismatch with Salryn's modern .NET host direction.

These risks are not justified for the core Salryn use case: controlled, local, business-readable PDFs generated from Salryn-owned canonical report datasets.

## What remains true from prior work

Previous Crystal work is not wasted.

It remains useful as:

1. Compatibility parking documentation.
2. A future isolated worker boundary if `.rpt` compatibility is required.
3. Risk evidence explaining why Crystal is not the default path.
4. A disciplined renderer boundary that prevented direct database/report-template coupling.
5. A reminder that runtime/legal/installer proof must precede any Crystal acceptance claim.

The following remain valid and must not be rewritten in this strategy revision:

- PRE-CRYSTAL dataset spine.
- QA1 hardening.
- Server-owned dataset generation.
- Range and row caps.
- Content and envelope hashing.
- Renderer-neutral contracts.
- Output-kind allow-list.
- Crystal worker-only decision as optional compatibility lane.
- Crystal-M2 runtime checklist as parking documentation.
- M5/RMO canonical accounting/reporting projection.

## New primary architecture

Preferred direction:

```text
Salryn canonical reporting projection
  -> Salryn report dataset envelope
  -> native PDF renderer adapter
  -> controlled PDF artifact
  -> artifact metadata/hash
  -> preview/export surface
```

Not allowed:

```text
Report template -> direct mutable database query -> duplicated VAT/refund/void/tax formulas
```

Not allowed for native PDF either:

- Caller-supplied template paths.
- Arbitrary SQL.
- Arbitrary filesystem output paths.
- UI-side accounting totals.
- Renderer-specific tax formulas.
- Production official posting activation.
- eSales transmission activation.

## Native PDF engine candidate criteria

A candidate engine may proceed only if it satisfies the later M2 probe criteria:

- Free or acceptable licensing for Salryn use.
- .NET-native integration compatible with Salryn's current target direction.
- No external proprietary runtime installer required for basic PDF generation.
- Deterministic enough for artifact hashing and repeatable proof.
- Capable of tables, headers, footers, page numbers, basic typography, and business document layout.
- Does not require direct database access.
- Can consume Salryn-owned dataset DTOs.
- Can run in local host flow without printer integration.
- Can fail closed and return metadata/errors without crashing the host.

PDFsharp/MigraDoc is the preferred first candidate because it appears aligned with PDF-first, .NET-native document generation. This statement is a direction marker, not a verified package decision. M2 must still perform package restore/build/license checks.

## Crystal parking rule

Crystal may return only through an explicit compatibility lane.

Crystal remains:

- Disabled by default.
- Isolated from Salryn's main host.
- Worker-boundary only.
- No direct in-process dependency in Salryn host.
- No direct database access from `.rpt` templates.
- No arbitrary `.rpt` upload.
- No arbitrary SQL.
- No caller filesystem path.
- No installer change until a release-engineering lane explicitly approves it.

## Strategy decision status

Decision type: strategy revision and phase planning only.

Runtime behavior changed: no.

Source code changed: no.

Packages added: no.

Renderer implemented: no.

PDF proof claimed: no.

Installer touched: no.

Sandbox touched: no.

Installer branch touched: no.
