# BUILD ONLY: stages Salryn.Api.Local + React dist for MSI packaging.
# Does not install, does not touch production ProgramData, does not require admin.
# If WiX is missing, app staging still runs and the script exits with a clear message.

[CmdletBinding()]
param(
    [string]$Version = "0.5.0",
    [switch]$DryRun,
    [switch]$Help,
    [switch]$SkipWebBuild,
    [ValidateSet("framework-dependent", "self-contained")]
    [string]$PublishMode = "framework-dependent"
)

$ErrorActionPreference = "Stop"

function Write-Info([string]$Message) { Write-Host "[installer] $Message" }
function Write-Warn([string]$Message) { Write-Warning "[installer] $Message" }

if ($Help) {
    Write-Host @"
Build-SalrynMsi.ps1

  Stages a production-oriented publish of Salryn.Api.Local and the React web dist.
  Optionally builds an MSI if WiX Toolset is available.

Parameters:
  -Version <semver>           Product/installer version label (default 0.5.0)
  -DryRun                     Publish + stage only; never invoke WiX
  -SkipWebBuild               Reuse existing src/Salryn.App.Web/dist
  -PublishMode                framework-dependent (default) | self-contained
  -Help                       Show this help

Outputs:
  artifacts\installer\app\
  artifacts\installer\msi\
  artifacts\installer\logs\

Does NOT:
  - elevate / install MSI
  - modify %ProgramData%\Salryn
  - add firewall rules
  - call cloud/license services
"@
    exit 0
}

function Find-RepoRoot {
    $current = (Resolve-Path $PSScriptRoot).Path
    while ($true) {
        if (Test-Path (Join-Path $current "Salryn.sln")) {
            return $current
        }
        $parent = Split-Path -Parent $current
        if ([string]::IsNullOrWhiteSpace($parent) -or $parent -eq $current) {
            throw "Could not locate Salryn.sln from $PSScriptRoot"
        }
        $current = $parent
    }
}

function Test-WixAvailable {
    $wix = Get-Command wix -ErrorAction SilentlyContinue
    if ($wix) { return @{ Tool = "wix"; Path = $wix.Source } }
    $candle = Get-Command candle -ErrorAction SilentlyContinue
    $light = Get-Command light -ErrorAction SilentlyContinue
    if ($candle -and $light) {
        return @{ Tool = "candle-light"; Path = $candle.Source }
    }
    return $null
}

$repoRoot = Find-RepoRoot
Set-Location $repoRoot

$artifactRoot = Join-Path $repoRoot "artifacts\installer"
$appStage = Join-Path $artifactRoot "app"
$msiStage = Join-Path $artifactRoot "msi"
$logDir = Join-Path $artifactRoot "logs"
$publishDir = Join-Path $appStage "publish"
$webDistSource = Join-Path $repoRoot "src\Salryn.App.Web\dist"
$stagedWebDist = Join-Path $publishDir "src\Salryn.App.Web\dist"
$msiName = "Salryn-$Version-x64.msi"
$msiPath = Join-Path $msiStage $msiName

New-Item -ItemType Directory -Force -Path $appStage, $msiStage, $logDir | Out-Null

$logFile = Join-Path $logDir ("build-" + (Get-Date -Format "yyyyMMdd-HHmmss") + ".log")
function Log([string]$Message) {
    $line = "{0} {1}" -f (Get-Date -Format "o"), $Message
    Add-Content -Path $logFile -Value $line
    Write-Info $Message
}

Log "Repo root: $repoRoot"
Log "Version: $Version"
Log "PublishMode: $PublishMode"
Log "DryRun: $DryRun"
Log "Log: $logFile"

# --- Web build ---
if (-not $SkipWebBuild) {
    Log "Building React web (npm run build)..."
    Push-Location (Join-Path $repoRoot "src\Salryn.App.Web")
    try {
        npm run build
        if ($LASTEXITCODE -ne 0) {
            throw "npm run build failed with exit code $LASTEXITCODE"
        }
    }
    finally {
        Pop-Location
    }
}
else {
    Log "SkipWebBuild set; reusing existing web dist if present."
}

if (-not (Test-Path (Join-Path $webDistSource "index.html"))) {
    throw "Web dist missing index.html at $webDistSource. Run npm run build or omit -SkipWebBuild."
}

# --- Publish API ---
if (Test-Path $publishDir) {
    Remove-Item -Recurse -Force $publishDir
}
New-Item -ItemType Directory -Force -Path $publishDir | Out-Null

$apiProject = Join-Path $repoRoot "src\Salryn.Api.Local\Salryn.Api.Local.csproj"
$publishArgs = @(
    "publish", $apiProject,
    "-c", "Release",
    "-o", $publishDir,
    "/p:UseAppHost=true"
)

if ($PublishMode -eq "self-contained") {
    $publishArgs += @("-r", "win-x64", "--self-contained", "true")
}
else {
    $publishArgs += @("--self-contained", "false")
}

Log "dotnet $($publishArgs -join ' ')"
& dotnet @publishArgs
if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish failed with exit code $LASTEXITCODE"
}

# Stage web dist in a layout LocalApiApplicationFactory can resolve when CWD/base is publishDir
# (searches for Salryn.sln upward — place a marker + dist tree).
$markerSln = Join-Path $publishDir "Salryn.sln"
if (-not (Test-Path $markerSln)) {
    # Minimal marker so ResolveWebDistPath can find a "repo root" without shipping full solution.
    Set-Content -Path $markerSln -Value "# Salryn installer staging marker (not a full solution).`n"
}
if (Test-Path $stagedWebDist) {
    Remove-Item -Recurse -Force $stagedWebDist
}
New-Item -ItemType Directory -Force -Path (Split-Path -Parent $stagedWebDist) | Out-Null
Copy-Item -Recurse -Force $webDistSource $stagedWebDist
Log "Staged web dist -> $stagedWebDist"

# Version stamp for operators
$stamp = Join-Path $publishDir "salryn-installer-stage.txt"
@(
    "ProductVersion=$Version"
    "StagedUtc=$((Get-Date).ToUniversalTime().ToString('o'))"
    "PublishMode=$PublishMode"
    "Entry=Salryn.Api.Local"
    "ProductionDataHint=%ProgramData%\Salryn"
    "DoNotShipDevFlag=do not launch with --dev in production shortcuts"
) | Set-Content -Path $stamp
Log "Wrote $stamp"

# --- WiX ---
$wix = Test-WixAvailable
$wixProject = Join-Path $repoRoot "installer\Salryn.Installer.wixproj"

if ($DryRun) {
    Log "DryRun: skipping MSI generation. Publish stage is ready at $publishDir"
    Log "Expected MSI path (when built): $msiPath"
    Write-Host ""
    Write-Host "STAGING OK (DryRun)."
    Write-Host "App stage: $publishDir"
    exit 0
}

if (-not $wix) {
    Write-Warn "WiX Toolset not found on PATH (wix or candle/light)."
    Write-Warn "App publish stage completed successfully without MSI."
    Write-Warn "Install WiX, then re-run without -DryRun to produce $msiName."
    Write-Host "App stage: $publishDir"
    exit 0
}

if (-not (Test-Path $wixProject)) {
    Write-Warn "WiX project not found at $wixProject"
    Write-Warn "Scaffold incomplete for automated MSI. App stage is still usable for M1B."
    Write-Host "App stage: $publishDir"
    exit 0
}

Log "WiX detected ($($wix.Tool)): $($wix.Path)"
Log "Building MSI via $wixProject (M1 skeleton - may require M1B completion)..."

try {
    & dotnet build $wixProject -c Release "/p:SalrynPublishDir=$publishDir" "/p:SalrynVersion=$Version" "/p:SalrynMsiOutDir=$msiStage"
    if ($LASTEXITCODE -ne 0) {
        throw "WiX project build failed with exit code $LASTEXITCODE"
    }
    Log "WiX build finished. Check $msiStage for MSI output."
}
catch {
    Write-Warn $_.Exception.Message
    Write-Warn "MSI generation failed; publish stage remains at $publishDir"
    exit 1
}

Write-Host ""
Write-Host "INSTALLER STAGE COMPLETE"
Write-Host "App: $publishDir"
Write-Host "MSI folder: $msiStage"
if (Test-Path $msiPath) {
    $hash = (Get-FileHash -Algorithm SHA256 -Path $msiPath).Hash
    Write-Host "MSI: $msiPath"
    Write-Host "SHA256: $hash"
}
else {
    Write-Warn "Expected MSI not found at $msiPath - open WiX project / M1B if packaging incomplete."
}

exit 0
