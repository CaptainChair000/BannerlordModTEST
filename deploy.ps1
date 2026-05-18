# Bannerlord Coop Mod Deploy Script
# Otomatik build ve deploy işlemi

param(
    [string]$SolutionDir = "",
    [string]$TargetDir = "",
    [string]$TargetFileName = "",
    [string]$Libs = "LiteNetLib.dll,RailgunNet.dll,NLog.dll,Stateless.dll"
)

$ErrorActionPreference = "Stop"

# Proje kökünü bul - script'in kendisinin bulunduğu dizin
$ProjectRoot = Split-Path -Parent $MyInvocation.MyCommand.Path

# Eğer SolutionDir geçilmişse ve geçerliyse onu kullan
if ($SolutionDir -and $SolutionDir -ne '' -and $SolutionDir -ne '*Undefined*') {
    # SolutionDir genellikle source\Coop\ olduğundan, bir üst dizin proje köküdür
    if (Test-Path (Join-Path $SolutionDir "..")) {
        $ProjectRoot = Resolve-Path (Join-Path $SolutionDir "..")
    }
}

Write-Host "[DEPLOY] Project root: $ProjectRoot" -ForegroundColor Cyan

# Config.json'dan version ve modsDir oku
$configPath = Join-Path $ProjectRoot "config.json"
if (-not (Test-Path $configPath)) {
    Write-Error "[DEPLOY] ERROR: config.json not found at $configPath"
    exit 1
}

$config = Get-Content $configPath | ConvertFrom-Json
$modsDir = $config.modsDir
$version = $config.version

Write-Host "[DEPLOY] Current version: $version" -ForegroundColor Yellow
Write-Host "[DEPLOY] Target modsDir: $modsDir" -ForegroundColor Yellow

# Version bump (patch + 1)
try {
    $versionParts = $version.Split('.')
    $major = [int]$versionParts[0]
    $minor = [int]$versionParts[1]
    $patch = [int]$versionParts[2] + 1
    $newVersion = "$major.$minor.$patch"
    
    # Config.json'a yeni version'u yaz
    $config.version = $newVersion
    $config | ConvertTo-Json | Set-Content $configPath
    
    Write-Host "[DEPLOY] Version bumped: $version -> $newVersion" -ForegroundColor Green
    $version = $newVersion
} catch {
    Write-Warning "[DEPLOY] Failed to bump version: $_"
}

# Deploy bin klasörünü temizle ve oluştur
$deployBin = Join-Path $ProjectRoot "deploy\bin\Win64_Shipping_Client"
if (Test-Path $deployBin) {
    Remove-Item -Path $deployBin -Recurse -Force
    Write-Host "[DEPLOY] Cleaned deploy/bin/" -ForegroundColor Yellow
}
New-Item -ItemType Directory -Path $deployBin -Force | Out-Null

# SubModule.xml'i oluştur
$templatePath = Join-Path $ProjectRoot "template\SubModule.xml"
$subModulePath = Join-Path $ProjectRoot "deploy\SubModule.xml"

if (Test-Path $templatePath) {
    $template = Get-Content $templatePath -Raw
    $template = $template.Replace('${name}', 'Coop')
    $template = $template.Replace('${version}', $version)
    $template | Set-Content $subModulePath
    Write-Host "[DEPLOY] Generated SubModule.xml (version: $version)" -ForegroundColor Green
} else {
    Write-Error "[DEPLOY] ERROR: SubModule.xml template not found at $templatePath"
    exit 1
}

# DLL'leri kopyala
$sourceBin = if ($TargetDir) { $TargetDir } else { Join-Path $ProjectRoot "source\Coop\bin\Debug" }

$dllFiles = @("Coop.dll")
if ($Libs) {
    $dllFiles += $Libs.Split(',')
}

$copyErrors = @()
foreach ($dll in $dllFiles) {
    $source = Join-Path $sourceBin $dll
    if (Test-Path $source) {
        Copy-Item $source $deployBin
        Write-Host "[DEPLOY] Copied: $dll" -ForegroundColor Gray
    } else {
        $copyErrors += $dll
        Write-Warning "[DEPLOY] DLL not found: $source"
    }
}

if ($copyErrors.Count -eq $dllFiles.Count) {
    Write-Error "[DEPLOY] ERROR: No DLLs were copied. Build may have failed."
    exit 1
}

# Mods klasörüne deploy et (varsa)
if ($modsDir -and (Test-Path $modsDir)) {
    $coopModDir = Join-Path $modsDir "Coop"
    $coopBinDir = Join-Path $coopModDir "bin\Win64_Shipping_Client"
    
    # Klasörleri oluştur
    New-Item -ItemType Directory -Path $coopBinDir -Force | Out-Null
    
    # SubModule.xml'i kopyala
    Copy-Item $subModulePath $coopModDir -Force
    
    # DLL'leri kopyala
    Get-ChildItem $deployBin | Copy-Item -Destination $coopBinDir -Force
    
    Write-Host "[DEPLOY] Deployed to: $coopModDir" -ForegroundColor Green
} else {
    Write-Warning "[DEPLOY] modsDir not found or not set. Skipping mod deployment."
}

Write-Host "[DEPLOY] Done! Version: $version" -ForegroundColor Green
