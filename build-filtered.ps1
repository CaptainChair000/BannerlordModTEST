# Bannerlord Coop Mod - Filtreli Build Script
# Sadece önemli logları gösterir

param(
    [ValidateSet("Debug", "Release")]
    [string]$Configuration = "Debug",
    
    [switch]$NoDeploy
)

$ErrorActionPreference = "Stop"

# MSBuild path bul
$vs2022Path = "${env:ProgramFiles}\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\MSBuild.exe"
$vs2019Path = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\2019\Community\MSBuild\Current\Bin\MSBuild.exe"

$msbuild = $null
if (Test-Path $vs2022Path) {
    $msbuild = $vs2022Path
    Write-Host "[BUILD] Using Visual Studio 2022 MSBuild" -ForegroundColor Cyan
} elseif (Test-Path $vs2019Path) {
    $msbuild = $vs2019Path
    Write-Host "[BUILD] Using Visual Studio 2019 MSBuild" -ForegroundColor Cyan
} else {
    Write-Error "[BUILD] ERROR: MSBuild not found. Install Visual Studio 2019 or 2022."
    exit 1
}

# Proje kökü
$ProjectRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$SolutionPath = Join-Path $ProjectRoot "source\Coop.sln"

Write-Host "[BUILD] Building solution: $SolutionPath" -ForegroundColor Cyan
Write-Host "[BUILD] Configuration: $Configuration" -ForegroundColor Cyan
Write-Host ""

# Build
$output = & $msbuild $SolutionPath /p:Configuration=$Configuration 2>&1

# Filtrele ve göster
$filtered = $output | Where-Object { $_ -match '(error|warning|deploy\.ps1|Version bumped|Deployed|Build succeeded|Build FAILED|Done building)' }

foreach ($line in $filtered) {
    if ($line -match "error|FAILED") {
        Write-Host $line -ForegroundColor Red
    } elseif ($line -match "warning") {
        Write-Host $line -ForegroundColor Yellow
    } elseif ($line -match "succeeded|Deployed|bumped") {
        Write-Host $line -ForegroundColor Green
    } else {
        Write-Host $line
    }
}

# Build sonucunu kontrol et
if ($LASTEXITCODE -eq 0) {
    Write-Host ""
    Write-Host "[BUILD] SUCCESS! Build completed." -ForegroundColor Green
    
    if (-not $NoDeploy) {
        Write-Host "[BUILD] Deploy script ran automatically via AfterBuild target." -ForegroundColor Green
    }
} else {
    Write-Host ""
    Write-Host "[BUILD] FAILED! Check full output above." -ForegroundColor Red
    exit 1
}
