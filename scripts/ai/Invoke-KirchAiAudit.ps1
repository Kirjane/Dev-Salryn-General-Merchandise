$ErrorActionPreference = 'Stop'

# --------------------------------------------------
# Verify repository
# --------------------------------------------------

$RepoRoot = git rev-parse --show-toplevel 2>$null

if (-not $RepoRoot) {
    throw "Not inside a git repository."
}

Set-Location $RepoRoot

# --------------------------------------------------
# Ensure directories
# --------------------------------------------------

$Dirs = @(
    "KIRCH-AI",
    "KIRCH-AI\00-STATE",
    "KIRCH-AI\01-ARCHITECTURE",
    "KIRCH-AI\02-COMPLIANCE",
    "KIRCH-AI\03-PHASES",
    "KIRCH-AI\04-HANDOFFS",
    "KIRCH-AI\05-INDICES",
    "KIRCH-AI\99-TEMPLATES"
)

foreach ($Dir in $Dirs) {
    New-Item $Dir -ItemType Directory -Force | Out-Null
}

# --------------------------------------------------
# Git state
# --------------------------------------------------

$Branch = git branch --show-current
$Head = git rev-parse HEAD
$Commit = git log -1 --pretty=%s
$Status = git status --short

@"
# Branch State

Repository: Salryn

Branch:
$Branch

HEAD:
$Head

Latest Commit:
$Commit

Working Tree:
$(if ($Status) { "Dirty" } else { "Clean" })

Verified:
$(Get-Date -Format "yyyy-MM-dd HH:mm:ss")
"@ |
Set-Content "KIRCH-AI\00-STATE\BRANCH_STATE.md"

git log --oneline -20 |
Set-Content "KIRCH-AI\00-STATE\RECENT_COMMITS.txt"

# --------------------------------------------------
# Project Index
# --------------------------------------------------

Get-ChildItem -Recurse *.sln,*.csproj |
Sort-Object FullName |
Select-Object -Expand FullName |
Set-Content "KIRCH-AI\05-INDICES\PROJECT_INDEX.txt"

# --------------------------------------------------
# Migration Index
# --------------------------------------------------

Get-ChildItem -Recurse *Migration*.cs |
Sort-Object FullName |
Select-Object -Expand FullName |
Set-Content "KIRCH-AI\05-INDICES\MIGRATION_INDEX.txt"

# --------------------------------------------------
# Service Index
# --------------------------------------------------

Get-ChildItem -Recurse *.cs |
Select-String "interface I" |
ForEach-Object {
    "$($_.Path):$($_.Line.Trim())"
} |
Sort-Object |
Set-Content "KIRCH-AI\05-INDICES\SERVICE_INDEX.txt"

# --------------------------------------------------
# Contract Index
# --------------------------------------------------

Get-ChildItem -Recurse *.cs |
Select-String "record " |
ForEach-Object {
    "$($_.Path):$($_.Line.Trim())"
} |
Sort-Object |
Set-Content "KIRCH-AI\05-INDICES\CONTRACT_INDEX.txt"

# --------------------------------------------------
# Test Index
# --------------------------------------------------

Get-ChildItem -Recurse *Test*.csproj,*Tests*.csproj |
Sort-Object FullName |
Select-Object -Expand FullName |
Set-Content "KIRCH-AI\05-INDICES\TEST_INDEX.txt"

Write-Host ""
Write-Host "KIRCH-AI audit complete."
Write-Host "Branch: $Branch"
Write-Host "HEAD:   $Head"
Write-Host ""
# --------------------------------------------------
# CURRENT HANDOFF
# --------------------------------------------------

@"
Project: Salryn POS

Branch:
$Branch

HEAD:
$Head

Latest Sealed Phase:
J21-5E
Electronic Journal Schema Hardening

Current Focus:
L0
KIRCH-AI Evidence Infrastructure

Next Planned Phase:
J21-5F
Electronic Journal Append Contract Planning

Working Tree:
$(if ($Status) { "Dirty" } else { "Clean" })
"@ |
Set-Content "KIRCH-AI\04-HANDOFFS\CURRENT_HANDOFF.md"

# --------------------------------------------------
# NEXT PHASE
# --------------------------------------------------

@"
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
"@ |
Set-Content "KIRCH-AI\04-HANDOFFS\NEXT_PHASE.md"

# --------------------------------------------------
# SEALED PHASES
# --------------------------------------------------

@"
J21-2  Machine Profile Foundation
J21-3A Official Sequence Schema Foundation
J21-3B Official Sequence Allocation Service
J21-4A OfficialDocumentSnapshotDraft Contracts
J21-4B Snapshot Draft Builder
J21-4C Tax Bucket Draft Contracts
J21-4D Tax Bucket Validation
J21-5A Electronic Journal Boundary Planning
J21-5B Electronic Journal Schema Planning
J21-5C Electronic Journal Schema Foundation
J21-5D Electronic Journal Database Risk Audit
J21-5E Electronic Journal Schema Hardening
"@ |
Set-Content "KIRCH-AI\03-PHASES\SEALED_PHASES.md"

# --------------------------------------------------
# IMPLEMENTATION STATUS
# --------------------------------------------------

@"
Compliance Foundation:
High Maturity

Operational Behavior:
Partial

Output Layer:
Mostly Missing

Government Integration:
Unknown

Implemented:

- Machine Profiles
- Official Sequence Foundations
- Sequence Allocation Foundations
- Snapshot Draft Contracts
- Snapshot Draft Builder
- Tax Bucket Draft Contracts
- Tax Validation
- Electronic Journal Planning
- Electronic Journal Schema
- Database Hardening
- Append-only protections

Missing:

- Journal Append Behavior
- Atomic Orchestration
- Checkout Integration
- Official Persistence
- Rendering
- Printing
- Reporting Execution
- Government Integration
"@ |
Set-Content "KIRCH-AI\02-COMPLIANCE\IMPLEMENTATION_STATUS.md"

