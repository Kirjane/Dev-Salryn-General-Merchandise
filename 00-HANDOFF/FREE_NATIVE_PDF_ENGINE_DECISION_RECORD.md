# Free Native PDF Engine Decision Record

Prepared: 2026-07-11

Repository: `Kirch-Nairu/Salryn`

Decision lane: `KIRCH-REPORTS-FREE-PRIMARY-M1-STRATEGY-REVISION`

## Decision statement

Salryn will pursue a free, native, PDF-first reporting engine as the primary report output path.

Crystal Reports is no longer the primary reporting engine. Crystal is parked as an optional isolated compatibility worker only.

Preferred first candidate for the primary engine: **PDFsharp/MigraDoc or equivalent free .NET-native PDF engine**, subject to M2 package restore, build, license, and minimal integration probe.

## Status of this record

This is a strategy decision record, not an implementation record.

This branch does not:

- add NuGet packages;
- add PDFsharp or MigraDoc;
- add renderer implementation code;
- add Crystal code;
- add SAP packages;
- add Crystal binaries;
- add `.rpt` files;
- add templates;
- add printer logic;
- touch installer packaging;
- claim PDF proof;
- claim legal/licensing approval;
- rewrite RMO/M5 accounting/reporting logic.

## Context

Salryn already has the difficult part of reporting: a canonical dataset spine.

The existing architecture has these assets:

- report catalog;
- server-owned dataset generation;
- report-kind allow-list;
- range and row caps;
- content hash and envelope hash;
- renderer abstraction;
- output-kind allow-list;
- artifact metadata contract;
- Crystal worker protocol parking;
- fail-closed unavailable renderer behavior.

Those assets are renderer-neutral. They should serve a native PDF renderer first.

## Why free/native PDF is primary

A native PDF engine better fits Salryn's product direction because it can be owned, tested, and shipped as part of Salryn without turning the reporting stack into a runtime/vendor compatibility project.

Strategic benefits:

- Lower licensing risk.
- Lower runtime installation risk.
- Lower installer/deployment risk.
- Better alignment with Salryn's modern .NET direction.
- Easier CI/build verification.
- Easier artifact hash/control metadata.
- Better long-term maintainability.
- No `.rpt` template governance as the default path.
- No dependency on client-side Crystal viewer/editor behavior.

## Why Crystal remains parked

Crystal still has a valid place as optional compatibility infrastructure.

It may be needed when:

- a client requires `.rpt` compatibility;
- an accountant or external process demands Crystal output;
- a legacy workflow requires Crystal templates;
- a future integration explicitly needs SAP Crystal Reports behavior.

Even then, Crystal must remain isolated:

- worker process only;
- disabled by default;
- no direct in-process dependency in Salryn host;
- no direct template database access;
- allow-listed templates only;
- no arbitrary SQL;
- no arbitrary `.rpt` upload;
- no caller filesystem paths;
- no installer work without a dedicated release-engineering lane.

## Candidate evaluation criteria for M2

The M2 package probe must answer these questions before implementation proceeds:

1. Can the candidate package restore cleanly from public/package-approved feeds?
2. Does it build against Salryn's current target framework direction?
3. Is the license acceptable for Salryn's planned use?
4. Does it avoid proprietary runtime installers for basic PDF generation?
5. Can it generate a PDF in a controlled output path?
6. Can artifact SHA-256 and metadata be produced deterministically?
7. Can it consume Salryn dataset DTOs without direct database access?
8. Can it be tested through CoreSmoke without UI/manual proof?
9. Does it avoid printer logic?
10. Does it preserve fail-closed behavior?

## M2 preferred branch

Recommended next branch:

`KIRCH-REPORTS-FREE-PRIMARY-M2-PDFSHARP-MIGRADOC-PACKAGE-PROBE`

M2 should be narrow. It should not generate a business PDF yet unless explicitly rescoped.

## Acceptance for this M1 record

This decision record is acceptable if:

- it exists on a branch created from the exact M2 base SHA;
- the diff is documentation-only;
- the decision clearly states native PDF is primary;
- Crystal is parked as optional compatibility only;
- PDFsharp/MigraDoc is named as first candidate pending probe;
- no package/runtime/template/installer/code changes are present;
- Codex can build and run existing gates without behavior changes.

## Non-claims

This document does not claim:

- PDFsharp/MigraDoc has already been accepted;
- any package has restored;
- any package license is approved;
- any PDF has been generated;
- any rendering works;
- any Crystal runtime works;
- any print path exists;
- any BIR/SAP/legal compliance status changed.
