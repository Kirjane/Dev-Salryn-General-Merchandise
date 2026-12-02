# Bounded positive and negative regression suite for setup basename containment
# and RC1/RC2 version mapping in tools\installer\Build-SalrynBetaRc1Installer.ps1.
# Uses ONLY disposable sentinel files under %TEMP%; never touches host or repo files.

[CmdletBinding()]
param()

$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$buildScript = Join-Path $repoRoot "tools\installer\Build-SalrynBetaRc1Installer.ps1"
if (-not (Test-Path -LiteralPath $buildScript)) {
    throw "Build script not found: $buildScript"
}

# Load the exact production helper functions via AST from Build-SalrynBetaRc1Installer.ps1
$tokens = $null
$errors = $null
$ast = [System.Management.Automation.Language.Parser]::ParseFile($buildScript, [ref]$tokens, [ref]$errors)
if ($errors -and $errors.Count -gt 0) {
    throw "Build script failed PowerShell parse: $($errors[0].Message)"
}

$needed = @("Write-ProvenanceFailure", "Resolve-SetupBaseName", "Resolve-ContainedSetupExePath", "Remove-StaleSetupArtifacts")
foreach ($fnName in $needed) {
    $fnAst = $ast.Find({ param($n) $n -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $n.Name -eq $fnName }, $true)
    if ($null -eq $fnAst) { throw "Required function '$fnName' not found in $buildScript" }
    Invoke-Expression $fnAst.Extent.Text
}

# Stub Assert-OutputDirSafe and Assert-NoReparsePointsOrTraversal for isolated unit testing of Remove-StaleSetupArtifacts
function Assert-OutputDirSafe { param($ArtifactRoot, $RepoRoot, $HeadSha, $ExtraProtectedRoots) return $true }
function Assert-NoReparsePointsOrTraversal { param($RootDir, $HeadSha, $ContextLabel, $ReparseErrorCode) }

$runId = [Guid]::NewGuid().ToString("N").Substring(0, 10)
$tempRoot = Join-Path ([System.IO.Path]::GetTempPath()) "salryn-basename-qa-$runId"
$setupDir = Join-Path $tempRoot "setup"
$sentinelExe = Join-Path $tempRoot "sentinel.exe"
$dummySha = "0000000000000000000000000000000000000000"
New-Item -ItemType Directory -Force -Path $setupDir | Out-Null
[System.IO.File]::WriteAllText($sentinelExe, "disposable-sentinel-do-not-delete")

$passed = 0
$failed = 0

function Assert-Case {
    param([string]$Id, [bool]$Condition, [string]$Detail)
    if ($Condition) {
        $script:passed++
        Write-Host "[PASS] $Id : $Detail"
    } else {
        $script:failed++
        Write-Host "[FAIL] $Id : $Detail"
    }
}

try {
    # 1. Negative: public -OutputBaseFilename override must no longer exist on CLI
    $psi = New-Object System.Diagnostics.ProcessStartInfo
    $psi.FileName = "powershell.exe"
    $psi.Arguments = "-NoProfile -ExecutionPolicy Bypass -File `"$buildScript`" -OutputBaseFilename `"..\sentinel`" -Help"
    $psi.UseShellExecute = $false
    $psi.RedirectStandardOutput = $true
    $psi.RedirectStandardError = $true
    $psi.CreateNoWindow = $true
    $p = [System.Diagnostics.Process]::Start($psi)
    $p.WaitForExit()
    $cliExit = $p.ExitCode
    Assert-Case "NEG-CLI-OVERRIDE-REMOVED" (($cliExit -ne 0) -and (Test-Path -LiteralPath $sentinelExe)) "exit=$cliExit sentinelIntact=$(Test-Path -LiteralPath $sentinelExe)"

    # 2. Negative: Resolve-ContainedSetupExePath rejects traversal, rooted, separators, colons, invalid, reserved
    $badCases = @(
        @{ Id = "NEG-TRAVERSAL-BACKSLASH"; Name = "..\sentinel" },
        @{ Id = "NEG-TRAVERSAL-DOUBLE"; Name = "..\..\sentinel" },
        @{ Id = "NEG-TRAVERSAL-SLASH"; Name = "../sentinel" },
        @{ Id = "NEG-ROOTED-DRIVE"; Name = "C:\Temp\sentinel" },
        @{ Id = "NEG-ROOTED-SLASH"; Name = "\sentinel" },
        @{ Id = "NEG-SUBDIR-BACKSLASH"; Name = "sub\sentinel" },
        @{ Id = "NEG-SUBDIR-SLASH"; Name = "sub/sentinel" },
        @{ Id = "NEG-COLON"; Name = "bad:name" },
        @{ Id = "NEG-EMPTY"; Name = "" },
        @{ Id = "NEG-WHITESPACE"; Name = "   " },
        @{ Id = "NEG-TRAILING-DOT"; Name = "SalrynSetup." },
        @{ Id = "NEG-SPACES"; Name = "Salryn Setup" },
        @{ Id = "NEG-RESERVED-CON"; Name = "CON" },
        @{ Id = "NEG-RESERVED-NUL"; Name = "nul.test" },
        @{ Id = "NEG-RESERVED-COM1"; Name = "COM1" }
    )
    foreach ($tc in $badCases) {
        $rejected = $false
        $code = ""
        try {
            [void](Resolve-ContainedSetupExePath -SetupDir $setupDir -SetupBaseName $tc.Name -HeadSha $dummySha)
        } catch {
            $msg = $_.Exception.Message
            if ($msg -match 'code=(INVALID_SETUP_BASENAME|SETUP_PATH_ESCAPES_DIR)') {
                $rejected = $true
                $code = $Matches[1]
            }
        }
        Assert-Case $tc.Id ($rejected -and (Test-Path -LiteralPath $sentinelExe)) "code=$code sentinelIntact=$(Test-Path -LiteralPath $sentinelExe)"
    }

    # 3. Negative: Remove-StaleSetupArtifacts refuses traversal and NEVER deletes parent sentinel.exe
    $cleanupRejected = $false
    $cleanupCode = ""
    try {
        Remove-StaleSetupArtifacts -SetupDir $setupDir -ArtifactRoot $tempRoot -RepoRoot $repoRoot -HeadSha $dummySha -SetupBaseName "..\sentinel"
    } catch {
        $msg = $_.Exception.Message
        if ($msg -match 'code=(INVALID_SETUP_BASENAME|SETUP_PATH_ESCAPES_DIR)') {
            $cleanupRejected = $true
            $cleanupCode = $Matches[1]
        }
    }
    Assert-Case "NEG-CLEANUP-SENTINEL-PROTECTED" ($cleanupRejected -and (Test-Path -LiteralPath $sentinelExe)) "code=$cleanupCode sentinelIntact=$(Test-Path -LiteralPath $sentinelExe)"

    # 4. Positive: RC1, RC2, and provenance version mapping + canonical containment
    $rc1Base = Resolve-SetupBaseName -Version "0.1.0-rc1"
    $rc2Base = Resolve-SetupBaseName -Version "0.1.0-rc2"
    $provBase = Resolve-SetupBaseName -Version "0.1.0-rc3.qa.provenance"
    Assert-Case "POS-RC1-MAPPING" ($rc1Base -eq "Salryn-General-Merchandise-BetaRC1-Setup") "mapped=$rc1Base"
    Assert-Case "POS-RC2-MAPPING" ($rc2Base -eq "Salryn-General-Merchandise-BetaRC2-Setup") "mapped=$rc2Base"
    Assert-Case "POS-PROVENANCE-COMPAT" ($provBase -eq "Salryn-General-Merchandise-BetaRC1-Setup") "mapped=$provBase"

    $rc1Path = Resolve-ContainedSetupExePath -SetupDir $setupDir -SetupBaseName $rc1Base -HeadSha $dummySha
    $rc2Path = Resolve-ContainedSetupExePath -SetupDir $setupDir -SetupBaseName $rc2Base -HeadSha $dummySha
    Assert-Case "POS-RC1-CONTAINED" ($rc1Path -eq (Join-Path $setupDir "Salryn-General-Merchandise-BetaRC1-Setup.exe")) "path=$rc1Path"
    Assert-Case "POS-RC2-CONTAINED" ($rc2Path -eq (Join-Path $setupDir "Salryn-General-Merchandise-BetaRC2-Setup.exe")) "path=$rc2Path"
}
finally {
    if (Test-Path -LiteralPath $tempRoot) {
        Remove-Item -LiteralPath $tempRoot -Recurse -Force -ErrorAction SilentlyContinue
    }
}

Write-Host "CONTAINMENT_SUITE_SUMMARY: PASS=$passed FAIL=$failed TOTAL=$($passed + $failed)"
if ($failed -gt 0) { exit 1 }
exit 0
