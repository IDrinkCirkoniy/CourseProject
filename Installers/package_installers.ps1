$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$projectRoot = Split-Path -Parent $scriptDir
$outDir = Join-Path $scriptDir "Output"
New-Item -ItemType Directory -Path $outDir -Force | Out-Null

Write-Host "=== Упаковка установщиков УтильКот ==="

function New-CleanZipFromFolder {
    param(
        [string]$SourceDir,
        [string]$ZipPath,
        [string[]]$ExcludeDirNames = @()
    )

    if (Test-Path $ZipPath) { Remove-Item $ZipPath -Force }
    $fs = [System.IO.File]::Create($ZipPath)
    $zip = New-Object System.IO.Compression.ZipArchive($fs, [System.IO.Compression.ZipArchiveMode]::Create)
    try {
        $basePath = (Resolve-Path $SourceDir).Path.TrimEnd('\') + '\'
        $files = Get-ChildItem -Path $SourceDir -Recurse -File
        foreach ($f in $files) {
            $rel = $f.FullName.Substring($basePath.Length)
            $skip = $false
            foreach ($ex in $ExcludeDirNames) {
                if ($rel.StartsWith("$ex\", [System.StringComparison]::OrdinalIgnoreCase) -or
                    $rel.IndexOf("\$ex\", [System.StringComparison]::OrdinalIgnoreCase) -ge 0) {
                    $skip = $true
                    break
                }
            }
            if ($skip) { continue }

            $entryName = $rel.Replace('\', '/')
            $entry = $zip.CreateEntry($entryName, [System.IO.Compression.CompressionLevel]::Optimal)
            $es = $entry.Open()
            try {
                $srcStream = [System.IO.File]::OpenRead($f.FullName)
                try {
                    $srcStream.CopyTo($es)
                } finally {
                    $srcStream.Dispose()
                }
            } finally {
                $es.Dispose()
            }
        }
    } finally {
        $zip.Dispose()
        $fs.Dispose()
    }
}

# 1. Windows
$winBuildDir = Join-Path $projectRoot "Builds\Windows"
$winExe = Join-Path $winBuildDir "UtilCat.exe"
if (Test-Path $winExe) {
    $winZip = Join-Path $outDir "UtilCat_Windows_Portable.zip"
    Write-Host "[Windows] Упаковываю переносимый архив $winZip..."
    New-CleanZipFromFolder -SourceDir $winBuildDir -ZipPath $winZip -ExcludeDirNames @(
        "UtilCat_BackUpThisFolder_ButDontShipItWithYourGame",
        "UtilCat_BurstDebugInformation_DoNotShip"
    )
    $sizeMb = [Math]::Round((Get-Item $winZip).Length / 1MB, 1)
    Write-Host "[Windows] Готово: $winZip ($sizeMb MB)"

    # Если установлен Inno Setup 6, дополнительно собираем .exe-установщик
    $issFile = Join-Path $scriptDir "Windows\UtilCat_Installer.iss"
    $isccCandidates = @(
        "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
        "${env:ProgramFiles}\Inno Setup 6\ISCC.exe"
    )
    $iscc = $isccCandidates | Where-Object { Test-Path $_ } | Select-Object -First 1
    if ($iscc -and (Test-Path $issFile)) {
        Write-Host "[Windows] Найден Inno Setup, собираю UtilCat_Setup_Win64.exe..."
        & $iscc $issFile
    }
} else {
    Write-Host "[Windows] Билд $winExe не найден. Сначала соберите Windows в Unity."
}

# 2. macOS
$macAppDir = Join-Path $projectRoot "Builds\macOS\UtilCat.app"
$macPlist = Join-Path $macAppDir "Contents\Info.plist"
if (Test-Path $macPlist) {
    $macZip = Join-Path $outDir "UtilCat_macOS.zip"
    Write-Host "[macOS] Упаковываю $macZip..."
    New-CleanZipFromFolder -SourceDir (Join-Path $projectRoot "Builds\macOS") -ZipPath $macZip
    $macSizeMb = [Math]::Round((Get-Item $macZip).Length / 1MB, 1)
    Write-Host "[macOS] Готово: $macZip ($macSizeMb MB)"
} else {
    Write-Host "[macOS] Полный билд Builds\macOS\UtilCat.app не найден — пропущено."
}

Write-Host "Готово. Результаты в папке: $outDir"
