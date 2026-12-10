$ErrorActionPreference = "Stop"

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$rootDir = Resolve-Path (Join-Path $scriptDir "..")
$outDir = Join-Path $scriptDir "Output"
New-Item -ItemType Directory -Force -Path $outDir | Out-Null

$winBuildDir = Join-Path $rootDir "Builds\Windows"
$macBuildApp = Join-Path $rootDir "Builds\macOS\UtilCat.app"
$issPath = Join-Path $scriptDir "Windows\UtilCat_Installer.iss"

Write-Host "=== Упаковка установщиков УтильКот ===" -ForegroundColor Cyan

# 1. Windows
if (Test-Path (Join-Path $winBuildDir "UtilCat.exe")) {
    $iscc = Get-Command "iscc.exe" -ErrorAction SilentlyContinue
    if (-not $iscc) {
        $defaultIscc = "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe"
        if (Test-Path $defaultIscc) {
            $iscc = Get-Item $defaultIscc
        }
    }

    if ($iscc) {
        Write-Host "[Windows] Найден Inno Setup, собираю UtilCat_Setup_Win64.exe..." -ForegroundColor Green
        & $iscc.Source $issPath
    } else {
        $winZip = Join-Path $outDir "UtilCat_Windows_Portable.zip"
        if (Test-Path $winZip) { Remove-Item $winZip -Force }
        Write-Host "[Windows] Inno Setup не найден, упаковываю переносимый архив $winZip..." -ForegroundColor Yellow
        Compress-Archive -Path "$winBuildDir\*" -DestinationPath $winZip -CompressionLevel Optimal
        Write-Host "Для создания .exe-установщика установите Inno Setup 6 (https://jrsoftware.org/isdl.php) и перезапустите скрипт." -ForegroundColor DarkGray
    }
} else {
    Write-Host "[Windows] Билд Builds\Windows\UtilCat.exe не найден. Соберите в Unity: Tools -> RhythmSort -> Build -> Build Windows (Win64)." -ForegroundColor Yellow
}

# 2. macOS
$macInfoPlist = Join-Path $macBuildApp "Contents\Info.plist"
$macExeDir = Join-Path $macBuildApp "Contents\MacOS"
if ((Test-Path $macInfoPlist) -and (Test-Path $macExeDir)) {
    $macZip = Join-Path $outDir "UtilCat_macOS.zip"
    if (Test-Path $macZip) { Remove-Item $macZip -Force }
    Write-Host "[macOS] Упаковываю UtilCat.app в $macZip..." -ForegroundColor Green
    Compress-Archive -Path $macBuildApp -DestinationPath $macZip -CompressionLevel Optimal
    Write-Host "[macOS] Для создания .dmg перенесите билд на Mac и запустите Installers/macOS/create_dmg.sh" -ForegroundColor DarkGray
} else {
    Write-Host "[macOS] Полноценный билд Builds\macOS\UtilCat.app не найден (отсутствует Contents\Info.plist / Contents\MacOS). Установите Mac Build Support в Unity Hub и соберите в Unity: Tools -> RhythmSort -> Build -> Build macOS." -ForegroundColor Yellow
}

Write-Host "Готово. Результаты в папке: $outDir" -ForegroundColor Cyan
