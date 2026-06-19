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