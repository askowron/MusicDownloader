<#
.SYNOPSIS
    Buduje instalator NSIS dla MusicDownloader: publish\MusicDownloader-<wersja>-setup.exe

.EXAMPLE
    .\build-installer.ps1                 # testy + publikacja aplikacji + instalator NSIS
    .\build-installer.ps1 -SkipPublish    # tylko instalator (używa istniejącego publish\MusicDownloader)
    .\build-installer.ps1 -SkipTests      # publikacja bez testów + instalator

.WYMAGANIA
    Zainstalowany NSIS 3.x (makensis.exe) — https://nsis.sourceforge.io
#>
param(
    [switch]$SkipPublish,
    [switch]$SkipTests,
    [string]$Configuration = 'Release'
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$version = ([xml](Get-Content (Join-Path $root 'Directory.Build.props') -Raw)).Project.PropertyGroup.Version
if (-not $version) { $version = '1.0.0' }
$publishDir = Join-Path $root 'publish\MusicDownloader'
$installerDir = Join-Path $root 'installer'
$outFile = Join-Path $root "publish\MusicDownloader-$version-setup.exe"

Write-Host "== MusicDownloader $version — instalator NSIS ==" -ForegroundColor Cyan

# 1) makensis
$makensis = Join-Path ${env:ProgramFiles(x86)} 'NSIS\makensis.exe'
if (-not (Test-Path $makensis)) {
    $cmd = Get-Command makensis.exe -ErrorAction SilentlyContinue
    if ($cmd) { $makensis = $cmd.Source }
}
if (-not ($makensis -and (Test-Path $makensis))) {
    throw 'Nie znaleziono makensis.exe. Zainstaluj NSIS 3.x (np. winget install NSIS.NSIS albo choco install nsis).'
}
Write-Host "-> NSIS: $makensis" -ForegroundColor DarkGray

# 2) publikacja aplikacji (testy + build + publish)
if (-not $SkipPublish) {
    $buildParams = @{ Configuration = $Configuration }
    if ($SkipTests) { $buildParams.SkipTests = $true }
    & (Join-Path $root 'build.ps1') @buildParams
    if ($LASTEXITCODE -ne 0) { throw 'build.ps1 zakończył się błędem.' }
}

foreach ($required in 'MusicDownloader.exe', 'cli\musicdownloader.exe', 'tools\yt-dlp.exe', 'tools\ffmpeg.exe', 'tools\ffprobe.exe') {
    if (-not (Test-Path (Join-Path $publishDir $required))) {
        throw "Brak pliku publish\MusicDownloader\$required — najpierw uruchom build.ps1."
    }
}

# 3) bitmapy instalatora (jeśli ich brak)
$assetsDir = Join-Path $installerDir 'assets'
if (-not ((Test-Path (Join-Path $assetsDir 'welcome.bmp')) -and (Test-Path (Join-Path $assetsDir 'header.bmp')))) {
    Write-Host '-> Generowanie bitmap instalatora' -ForegroundColor Yellow
    & (Join-Path $installerDir 'make-assets.ps1') -OutDir $assetsDir
}

# 4) kompilacja instalatora
$sizeKb = [int][math]::Ceiling(((Get-ChildItem $publishDir -Recurse -File | Measure-Object Length -Sum).Sum) / 1KB)
Write-Host "-> Kompilacja instalatora (rozmiar aplikacji: $sizeKb KB, kompresja LZMA — może potrwać kilkadziesiąt sekund)…" -ForegroundColor Yellow
if (Test-Path $outFile) { Remove-Item $outFile -Force }

Push-Location $installerDir
try {
    & $makensis "/DVERSION=$version" "/DAPP_SIZE_KB=$sizeKb" '/V2' 'MusicDownloader.nsi'
    $code = $LASTEXITCODE
}
finally {
    Pop-Location
}
if ($code -ne 0) { throw "makensis zakończył się kodem $code." }
if (-not (Test-Path $outFile)) { throw "Nie utworzono pliku $outFile." }

$sizeMb = [math]::Round((Get-Item $outFile).Length / 1MB, 1)
Write-Host ("-> Gotowe: {0}  ({1} MB)" -f $outFile, $sizeMb) -ForegroundColor Green
