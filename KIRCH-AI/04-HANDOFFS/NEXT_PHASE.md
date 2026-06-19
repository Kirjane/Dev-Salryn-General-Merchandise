Phase:
J21-5F

Goal:
Freeze electronic journal append transaction contract.

Inputs:
- machineProfileId
- saleId
- cashierId
- terminalId
- documentKind
- sequenceScope
- businessYear
- snapshotEvidenceId

Outputs:
- journalEntryId
- sequenceId
- officialDocumentNumber
- originalEventId
- createdAtUtc
- failureResult

Atomic Boundary:

validate
allocate sequence
create journal anchor
create ORIGINAL event
commit

or

rollback everything

Non Goals:

- append implementation
- repositories
- SQLite writes
- checkout integration
- rendering
- printing
- official output
- BIR integration
