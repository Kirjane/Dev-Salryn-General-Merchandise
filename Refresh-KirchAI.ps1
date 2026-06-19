# =========================
# SALRYN L0 STABLE ENGINE v2
# =========================

$Branch = git branch --show-current
$Head = git rev-parse HEAD
$Commit = git log -1 --pretty=%s

$stateFile = "KIRCH-AI\STATE.locked.md"
$sessionFile = "KIRCH-AI\SESSION.md"
$lastHeadFile = "KIRCH-AI\.last_head"

# -------------------------
# IMMUTABLE STATE (ONLY ON HEAD CHANGE)
# -------------------------
$prevHead = ""
if (Test-Path $lastHeadFile) {
    $prevHead = Get-Content $lastHeadFile
}

if ($prevHead -ne $Head) {

@"
Branch: $Branch
HEAD: $Head
Commit: $Commit
"@ | Set-Content $stateFile

    $Head | Set-Content $lastHeadFile
}

# -------------------------
# RUNTIME SESSION (ALWAYS CHANGES)
# -------------------------
@"
Refresh Time: $(Get-Date -Format "yyyy-MM-dd HH:mm:ss")
Branch: $Branch
HEAD: $Head
Git Status:
$(git status --short)
"@ | Set-Content $sessionFile

Write-Host "SALRYN L0 STABLE ENGINE v2 COMPLETE"
