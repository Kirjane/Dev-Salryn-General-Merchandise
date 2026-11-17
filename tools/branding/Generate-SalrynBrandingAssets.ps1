# Generates General Merchandise branding assets from the approved repository sources.
# Run from repo root: powershell -File tools/branding/Generate-SalrynBrandingAssets.ps1

[CmdletBinding()]
param(
    [string]$SourceIcon,
    [string]$SourceBannerClear,
    [string]$SourceBannerFilled
)

$ErrorActionPreference = "Stop"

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

$repoRoot = Find-RepoRoot
$toolProject = Join-Path $repoRoot "tools\Salryn.Tools.BrandingAssets\Salryn.Tools.BrandingAssets.csproj"
$sourceRoot = Join-Path $repoRoot "assets\branding\general-merchandise\source"
if ([string]::IsNullOrWhiteSpace($SourceIcon)) { $SourceIcon = Join-Path $sourceRoot "salryn-gm-app-icon.png" }
if ([string]::IsNullOrWhiteSpace($SourceBannerClear)) { $SourceBannerClear = Join-Path $sourceRoot "salryn-gm-installer-lockup.png" }
if ([string]::IsNullOrWhiteSpace($SourceBannerFilled)) { $SourceBannerFilled = Join-Path $sourceRoot "salryn-gm-repo-banner.png" }

foreach ($path in @($SourceIcon, $SourceBannerClear, $SourceBannerFilled)) {
    if (-not (Test-Path -LiteralPath $path)) {
        throw "Missing approved source asset: $path"
    }
}

& dotnet run --project $toolProject -- `
    $repoRoot `
    $SourceIcon `
    $SourceBannerClear `
    $SourceBannerFilled

if ($LASTEXITCODE -ne 0) {
    throw "Branding asset generation failed with exit code $LASTEXITCODE"
}
