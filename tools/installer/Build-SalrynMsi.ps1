# BUILD ONLY: stages Salryn.Api.Local + React dist and optionally builds an MSI.
# Does not install, does not touch production ProgramData DB, does not require admin.
# Never invents MSI success if WiX/tooling is unavailable.

[CmdletBinding()]
param(
    [string]$Version = "0.5.0",
    [string]$Configuration = "Release",
    [string]$OutputDir = "",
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

  Stages a production-oriented publish of Salryn.Api.Local, Salryn.Launcher, and React web dist.
  Optionally builds an MSI via installer\Salryn.Installer.wixproj (WixToolset.Sdk).

Parameters:
  -Version <semver>           Product/installer version (default 0.5.0)
  -Configuration <name>       dotnet publish configuration (default Release)
  -OutputDir <path>           Artifact root (default artifacts\installer)
  -DryRun                     Publish + stage only; never invoke WiX
  -SkipWebBuild               Reuse existing src/Salryn.App.Web/dist
  -PublishMode                framework-dependent (default) | self-contained
  -Help                       Show this help

Outputs:
  <OutputDir>\staging\Salryn\     published API + launcher + dist\
  <OutputDir>\msi\                Salryn-<Version>-x64.msi when WiX succeeds
  <OutputDir>\msi\*.sha256.txt    SHA-256 of MSI when MSI exists
  <OutputDir>\logs\               script logs

Staging layout (installed / Program Files shape):
  Salryn.Launcher.exe             # Start Menu target
  Salryn.Api.Local.exe            # local host (not user-facing)
  *.dll / runtimes / config
  dist\index.html
  dist\assets\...

Does NOT:
  - elevate or install the produced MSI
  - modify %ProgramData%\Salryn data or delete salryn.db
  - add automatic firewall rules
  - call cloud / license / Vercel services
  - enable auto-update or licensing enforcement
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

function Test-WixSdkBuildable {
    param([string]$WixProject)
    if (-not (Test-Path $WixProject)) {
        return $false
    }
    # Prefer SDK-style project build (NuGet WixToolset.Sdk). Global wix CLI is optional.
    return $true
}

$repoRoot = Find-RepoRoot
Set-Location $repoRoot

if ([string]::IsNullOrWhiteSpace($OutputDir)) {
    $artifactRoot = Join-Path $repoRoot "artifacts\installer"
}
else {
    if ([System.IO.Path]::IsPathRooted($OutputDir)) {
        $artifactRoot = $OutputDir
    }
    else {
        $artifactRoot = Join-Path $repoRoot $OutputDir
    }
}

$stagingRoot = Join-Path $artifactRoot "staging"
$publishDir = Join-Path $stagingRoot "Salryn"
$msiStage = Join-Path $artifactRoot "msi"
$logDir = Join-Path $artifactRoot "logs"
$webDistSource = Join-Path $repoRoot "src\Salryn.App.Web\dist"
$stagedWebDist = Join-Path $publishDir "dist"
$msiName = "Salryn-$Version-x64.msi"
$msiPath = Join-Path $msiStage $msiName
$shaPath = Join-Path $msiStage ("$msiName.sha256.txt")

New-Item -ItemType Directory -Force -Path $stagingRoot, $msiStage, $logDir | Out-Null

$logFile = Join-Path $logDir ("build-" + (Get-Date -Format "yyyyMMdd-HHmmss") + ".log")
function Log([string]$Message) {
    $line = "{0} {1}" -f (Get-Date -Format "o"), $Message
    Add-Content -Path $logFile -Value $line
    Write-Info $Message
}

Log "Repo root: $repoRoot"
Log "Version: $Version"
Log "Configuration: $Configuration"
Log "PublishMode: $PublishMode"
Log "OutputDir: $artifactRoot"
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
    "-c", $Configuration,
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

$exePath = Join-Path $publishDir "Salryn.Api.Local.exe"
if (-not (Test-Path $exePath)) {
    throw "Published host missing: $exePath"
}

# --- Publish Launcher into same stage (Start Menu entry) ---
$launcherProject = Join-Path $repoRoot "src\Salryn.Launcher\Salryn.Launcher.csproj"
$launcherTemp = Join-Path $artifactRoot "launcher-publish"
if (Test-Path $launcherTemp) {
    Remove-Item -Recurse -Force $launcherTemp
}
New-Item -ItemType Directory -Force -Path $launcherTemp | Out-Null

$launcherArgs = @(
    "publish", $launcherProject,
    "-c", $Configuration,
    "-o", $launcherTemp,
    "/p:UseAppHost=true",
    "--self-contained", "false"
)
Log "dotnet $($launcherArgs -join ' ')"
& dotnet @launcherArgs
if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish Salryn.Launcher failed with exit code $LASTEXITCODE"
}

Get-ChildItem -Path $launcherTemp -File | ForEach-Object {
    Copy-Item -Force $_.FullName (Join-Path $publishDir $_.Name)
}
$launcherExe = Join-Path $publishDir "Salryn.Launcher.exe"
if (-not (Test-Path $launcherExe)) {
    throw "Published launcher missing: $launcherExe"
}
Log "Staged Salryn.Launcher -> $launcherExe"

# Stage React dist next to exe (production ResolveWebDistPath: BaseDirectory\dist)
if (Test-Path $stagedWebDist) {
    Remove-Item -Recurse -Force $stagedWebDist
}
Copy-Item -Recurse -Force $webDistSource $stagedWebDist
if (-not (Test-Path (Join-Path $stagedWebDist "index.html"))) {
    throw "Staged web dist missing index.html at $stagedWebDist"
}
Log "Staged React dist -> $stagedWebDist"

# Optional marker for any residual repo-shaped resolution during staging tests
$markerSln = Join-Path $publishDir "Salryn.sln"
if (-not (Test-Path $markerSln)) {
    Set-Content -Path $markerSln -Value "# Salryn installer staging marker (not a full solution).`n"
}

# Version stamp for operators (not a DB, safe to reinstall)
$stamp = Join-Path $publishDir "salryn-installer-stage.txt"
@(
    "ProductVersion=$Version"
    "StagedUtc=$((Get-Date).ToUniversalTime().ToString('o'))"
    "Configuration=$Configuration"
    "PublishMode=$PublishMode"
    "Entry=Salryn.Launcher"
    "HostProcess=Salryn.Api.Local"
    "HostUrl=http://127.0.0.1:5299/"
    "WebDist=dist\"
    "ProductionDataPath=%ProgramData%\Salryn\data\salryn.db"
    "DoNotShipDevFlag=do not launch with --dev in production shortcuts"
    "PreserveProgramData=upgrade and uninstall must preserve ProgramData data folder"
) | Set-Content -Path $stamp
Log "Wrote $stamp"

# --- WiX / MSI ---
$wixProject = Join-Path $repoRoot "installer\Salryn.Installer.wixproj"

if ($DryRun) {
    Log "DryRun: skipping MSI generation. Publish stage is ready at $publishDir"
    Log "Expected MSI path (when built): $msiPath"
    Write-Host ""
    Write-Host "STAGING OK (DryRun)."
    Write-Host "App stage: $publishDir"
    Write-Host "Launcher: $launcherExe"
    Write-Host "React dist: $stagedWebDist"
    exit 0
}

if (-not (Test-WixSdkBuildable -WixProject $wixProject)) {
    Write-Warn "WiX project not found at $wixProject"
    Write-Warn "App publish stage completed successfully without MSI."
    Write-Host "App stage: $publishDir"
    exit 1
}

Log "Building MSI via WixToolset.Sdk project: $wixProject"
Log "SalrynPublishDir=$publishDir"
Log "SalrynVersion=$Version"
Log "SalrynMsiOutDir=$msiStage"

$wixBuildArgs = @(
    "build", $wixProject,
    "-c", "Release",
    "/p:SalrynPublishDir=$publishDir",
    "/p:SalrynVersion=$Version",
    "/p:SalrynMsiOutDir=$msiStage",
    "/p:OutputPath=$msiStage",
    "/p:DefineConstants=SalrynVersion=$Version"
)

try {
    & dotnet @wixBuildArgs
    if ($LASTEXITCODE -ne 0) {
        throw "WiX project build failed with exit code $LASTEXITCODE"
    }
}
catch {
    Write-Warn $_.Exception.Message
    Write-Warn "MSI generation failed; publish stage remains at $publishDir"
    Write-Warn "Prerequisite: restore WixToolset.Sdk (dotnet restore on installer\Salryn.Installer.wixproj)."
    Write-Warn "Optional: install WiX Toolset CLI from https://wixtoolset.org/ and ensure NuGet can restore WixToolset.Sdk/5.0.2."
    Write-Host "App stage: $publishDir"
    exit 1
}

# Normalize MSI name if SDK emitted a slightly different path
if (-not (Test-Path $msiPath)) {
    $found = Get-ChildItem -Path $msiStage -Filter "*.msi" -ErrorAction SilentlyContinue |
        Sort-Object LastWriteTime -Descending |
        Select-Object -First 1
    if ($found) {
        if ($found.Name -ne $msiName) {
            $dest = Join-Path $msiStage $msiName
            Copy-Item -Force $found.FullName $dest
            Log "Copied $($found.Name) -> $msiName"
        }
    }
}

Write-Host ""
Write-Host "INSTALLER STAGE COMPLETE"
Write-Host "App: $publishDir"
Write-Host "MSI folder: $msiStage"

if (Test-Path $msiPath) {
    $hash = (Get-FileHash -Algorithm SHA256 -Path $msiPath).Hash
    @(
        "File=$msiName"
        "SHA256=$hash"
        "Version=$Version"
        "ComputedUtc=$((Get-Date).ToUniversalTime().ToString('o'))"
        "Note=Upload MSI + this hash to GitHub Release asset notes (unsigned)."
    ) | Set-Content -Path $shaPath
    Write-Host "MSI: $msiPath"
    Write-Host "SHA256: $hash"
    Write-Host "SHA file: $shaPath"
    Log "MSI SHA256=$hash written to $shaPath"
}
else {
    Write-Warn "Expected MSI not found at $msiPath after WiX build."
    Write-Warn "Do not claim MSI success. Staging remains at $publishDir"
    exit 1
}

exit 0
