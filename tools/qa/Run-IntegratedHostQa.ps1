<#
.SYNOPSIS
  Fail-closed disposable QA runner for Playwright `--project=integrated-host`.
  Starts an isolated ephemeral loopback RC2 Host with real unmodified licensing,
  temporary generated credentials, least-privilege QA personas, and safe own-process teardown.
#>
param(
    [int]$Port = 0,
    [string]$EvidenceDir = ""
)

$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
if (-not (Test-Path (Join-Path $repoRoot "Salryn.sln"))) {
    throw "FAIL-CLOSED: Could not locate Salryn.sln from $repoRoot"
}

# Allocate an ephemeral loopback port if not specified (never 5299)
if ($Port -eq 0) {
    $listener = [System.Net.Sockets.TcpListener]::new([System.Net.IPAddress]::Loopback, 0)
    $listener.Start()
    $Port = ([System.Net.IPEndPoint]$listener.LocalEndpoint).Port
    $listener.Stop()
}
if ($Port -eq 5299 -or $Port -lt 1024 -or $Port -gt 65535) {
    throw "FAIL-CLOSED: Invalid or forbidden port $Port."
}

$qaProj = Join-Path $repoRoot "tools\qa\Salryn.Tools.QaIntegratedHost\Salryn.Tools.QaIntegratedHost.csproj"
dotnet build $qaProj -c Release --nologo | Out-Null
if ($LASTEXITCODE -ne 0) { throw "QaIntegratedHost build failed (exit $LASTEXITCODE)." }

$qaExe = Join-Path $repoRoot "tools\qa\Salryn.Tools.QaIntegratedHost\bin\Release\net10.0-windows\Salryn.Tools.QaIntegratedHost.exe"

# 1. Execute negative safety self-tests before starting any host
& $qaExe --self-test
if ($LASTEXITCODE -ne 0) { throw "QaIntegratedHost negative safety self-tests failed (exit $LASTEXITCODE)." }

function New-TempPassword {
    param([string]$Prefix)
    $bytes = New-Object byte[] 12
    [System.Security.Cryptography.RandomNumberGenerator]::Fill($bytes)
    return "${Prefix}!" + [Convert]::ToHexString($bytes).Substring(0, 12)
}

$runId = [Guid]::NewGuid().ToString("N")
$tempRoot = Join-Path ([System.IO.Path]::GetTempPath()) "salryn-qa-disposable-$runId"
$markerPath = Join-Path $tempRoot "disposable-marker.json"
$token = [Guid]::NewGuid().ToString("N")
$hostUrl = "http://127.0.0.1:$Port"

$reqPass = New-TempPassword "Req"
$mgrPass = New-TempPassword "Mgr"
$admPass = New-TempPassword "Adm"
$legPass = New-TempPassword "Leg"

$env:SALRYN_INTEGRATED_HOST_URL = $hostUrl
$env:SALRYN_DISPOSABLE_TEST_TOKEN = $token
$env:SALRYN_DISPOSABLE_MARKER_PATH = $markerPath
$env:SALRYN_QA_REQUESTER_USER = "lpi-requester"
$env:SALRYN_QA_REQUESTER_PASS = $reqPass
$env:SALRYN_QA_MANAGER_USER = "lpi-manager"
$env:SALRYN_QA_MANAGER_PASS = $mgrPass
$env:SALRYN_QA_ADMIN_USER = "lpi-admin"
$env:SALRYN_QA_ADMIN_PASS = $admPass
$env:SALRYN_QA_LEGACY_USER = "lpi-legacy-finance"
$env:SALRYN_QA_LEGACY_PASS = $legPass
$env:SALRYN_QA_HOST_USERNAME = "lpi-admin"
$env:SALRYN_QA_HOST_PASSWORD = $admPass

$stdoutLog = if ($EvidenceDir) { Join-Path $EvidenceDir "qa-host-stdout.log" } else { Join-Path $tempRoot "qa-host-stdout.log" }
$stderrLog = if ($EvidenceDir) { Join-Path $EvidenceDir "qa-host-stderr.log" } else { Join-Path $tempRoot "qa-host-stderr.log" }
New-Item -ItemType Directory -Force -Path $tempRoot | Out-Null

$proc = $null
$pwExit = 1
try {
    $proc = Start-Process -FilePath $qaExe `
        -ArgumentList @("--host", "127.0.0.1", "--port", "$Port", "--data-root", $tempRoot) `
        -WorkingDirectory $repoRoot `
        -PassThru -NoNewWindow `
        -RedirectStandardOutput $stdoutLog `
        -RedirectStandardError $stderrLog

    $ready = $false
    for ($i = 0; $i -lt 40; $i++) {
        Start-Sleep -Milliseconds 500
        if ($proc.HasExited) { throw "QaIntegratedHost exited prematurely with code $($proc.ExitCode)." }
        try {
            $r = Invoke-WebRequest -Uri "$hostUrl/health" -TimeoutSec 2 -UseBasicParsing
            if ($r.StatusCode -eq 200) { $ready = $true; break }
        } catch {}
    }
    if (-not $ready) { throw "QaIntegratedHost did not become healthy on $hostUrl." }

    Push-Location (Join-Path $repoRoot "src\Salryn.App.Web")
    try {
        if ($EvidenceDir) {
            $env:PLAYWRIGHT_JSON_OUTPUT_NAME = Join-Path $EvidenceDir "integrated-host-results.json"
            npx playwright test --project=integrated-host --reporter=list,json
        } else {
            npx playwright test --project=integrated-host --reporter=list
        }
        $pwExit = $LASTEXITCODE
        if ($EvidenceDir -and (Test-Path "test-results\integrated-host-probe.json")) {
            Copy-Item "test-results\integrated-host-probe.json" (Join-Path $EvidenceDir "integrated-host-probe.json") -Force
        }
    } finally {
        Pop-Location
    }
}
finally {
    foreach ($v in @(
        "SALRYN_INTEGRATED_HOST_URL","SALRYN_DISPOSABLE_TEST_TOKEN","SALRYN_DISPOSABLE_MARKER_PATH",
        "SALRYN_QA_REQUESTER_USER","SALRYN_QA_REQUESTER_PASS","SALRYN_QA_MANAGER_USER","SALRYN_QA_MANAGER_PASS",
        "SALRYN_QA_ADMIN_USER","SALRYN_QA_ADMIN_PASS","SALRYN_QA_LEGACY_USER","SALRYN_QA_LEGACY_PASS",
        "SALRYN_QA_HOST_USERNAME","SALRYN_QA_HOST_PASSWORD","PLAYWRIGHT_JSON_OUTPUT_NAME"
    )) {
        Remove-Item "Env:$v" -ErrorAction SilentlyContinue
    }
    if ($proc -and -not $proc.HasExited) {
        Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue
    }
    Start-Sleep -Milliseconds 500
    if (Test-Path $tempRoot) {
        Remove-Item -Recurse -Force $tempRoot -ErrorAction SilentlyContinue
    }
}

exit $pwExit
