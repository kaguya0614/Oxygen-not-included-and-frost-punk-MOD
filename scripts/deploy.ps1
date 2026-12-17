param(
    [string]$Configuration = "Release",
    [switch]$SkipBuild,
    [switch]$PackageOnly
)

$ErrorActionPreference = "Stop"

$Root = Split-Path -Parent $PSScriptRoot
$Csproj = Join-Path $Root "src\FrostHearth.csproj"
$BinDir = Join-Path $Root "src\bin\$Configuration"
$DistDir = Join-Path $Root "dist\oni-frost-hearth"

if (-not $SkipBuild) {
    $msbuild = "C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\MSBuild.exe"
    if (-not (Test-Path $msbuild)) {
        throw "MSBuild not found at $msbuild"
    }
    Write-Host "[FrostHearth] Building ($Configuration)..." -ForegroundColor Cyan
    & $msbuild $Csproj -p:Configuration=$Configuration -v:minimal
    if ($LASTEXITCODE -ne 0) {
        throw "Build failed with exit code $LASTEXITCODE"
    }
}

Write-Host "[FrostHearth] Packaging to $DistDir ..." -ForegroundColor Cyan
if (Test-Path $DistDir) {
    Remove-Item $DistDir -Recurse -Force
}
New-Item -ItemType Directory -Path $DistDir, (Join-Path $DistDir "translations") -Force | Out-Null

Copy-Item (Join-Path $BinDir "FrostHearth.dll") $DistDir -Force
if (Test-Path (Join-Path $BinDir "FrostHearth.pdb")) {
    Copy-Item (Join-Path $BinDir "FrostHearth.pdb") $DistDir -Force
}
Copy-Item (Join-Path $Root "src\mod.yaml") $DistDir -Force
Copy-Item (Join-Path $Root "src\mod_info.yaml") $DistDir -Force

# Copy Traditional Chinese translations under zh, zh_hant, and zh_tw so it works with both official & workshop packs
$poSrc = Join-Path $Root "assets\strings\zh_hant.po"
foreach ($locale in @("zh.po", "zh_hant.po", "zh_tw.po")) {
    Copy-Item $poSrc (Join-Path $DistDir "translations\$locale") -Force
}

# Copy custom KAnim assets & mod preview cover
$animSrc = Join-Path $Root "assets\anim"
if (Test-Path $animSrc) {
    Copy-Item $animSrc (Join-Path $DistDir "anim") -Recurse -Force
}
$previewSrc = Join-Path $Root "assets\preview.png"
if (Test-Path $previewSrc) {
    Copy-Item $previewSrc (Join-Path $DistDir "preview.png") -Force
}

if (-not $PackageOnly) {
    $docs = [Environment]::GetFolderPath('MyDocuments')
    $devModDir = Join-Path $docs "Klei\OxygenNotIncluded\mods\Dev\oni-frost-hearth"
    Write-Host "[FrostHearth] Deploying to $devModDir ..." -ForegroundColor Green
    if (Test-Path $devModDir) {
        Remove-Item $devModDir -Recurse -Force
    }
    New-Item -ItemType Directory -Path $devModDir -Force | Out-Null
    Copy-Item (Join-Path $DistDir "*") $devModDir -Recurse -Force
    Write-Host "[FrostHearth] Deployed successfully!" -ForegroundColor Green
} else {
    Write-Host "[FrostHearth] Packaged successfully to $DistDir" -ForegroundColor Green
}
