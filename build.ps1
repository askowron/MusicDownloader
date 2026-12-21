<#
.SYNOPSIS
    Buduje, testuje i publikuje MusicDownloader (aplikacja WPF + CLI) do katalogu publish\MusicDownloader.

.EXAMPLE
    .\build.ps1                 # testy + publikacja framework-dependent (wymaga .NET 10 Desktop Runtime)
    .\build.ps1 -SelfContained  # publikacja samodzielna (zawiera runtime .NET 10, ~180 MB więcej)
    .\build.ps1 -SkipTests      # szybka publikacja bez testów
#>
param(
    [switch]$SelfContained,
    [switch]$SkipTests,
    [string]$Configuration = 'Release',
    [string]$OutputDir = (Join-Path $PSScriptRoot 'publish\MusicDownloader')
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$version = ([xml](Get-Content (Join-Path $root 'Directory.Build.props') -Raw)).Project.PropertyGroup.Version
if (-not $version) { $version = '1.0.0' }
Write-Host "== MusicDownloader $version ==" -ForegroundColor Cyan

if (-not $SkipTests) {
    Write-Host '-> Testy jednostkowe i integracyjne (Core)' -ForegroundColor Yellow
    dotnet test (Join-Path $root 'tests\MusicDownloader.Core.Tests\MusicDownloader.Core.Tests.csproj') -c $Configuration --nologo -v q
    if ($LASTEXITCODE -ne 0) { throw 'Testy nie powiodły się.' }
}

if (Test-Path $OutputDir) { Remove-Item $OutputDir -Recurse -Force }
New-Item -ItemType Directory -Force -Path $OutputDir | Out-Null

$sc = if ($SelfContained) { 'true' } else { 'false' }
$runtime = if ($SelfContained) { @('-r', 'win-x64', '--self-contained', 'true') } else { @() }

Write-Host '-> Publikacja aplikacji WPF' -ForegroundColor Yellow
dotnet publish (Join-Path $root 'src\MusicDownloader.App\MusicDownloader.App.csproj') -c $Configuration -o $OutputDir --nologo -v q `
    -p:SelfContained=$sc @runtime
if ($LASTEXITCODE -ne 0) { throw 'Publikacja aplikacji nie powiodła się.' }

Write-Host '-> Publikacja CLI' -ForegroundColor Yellow
# CLI trafia do podkatalogu cli (nazwy plików musicdownloader.* kolidowałyby z MusicDownloader.* na Windows).
$cliDir = Join-Path $OutputDir 'cli'
dotnet publish (Join-Path $root 'src\MusicDownloader.Cli\MusicDownloader.Cli.csproj') -c $Configuration -o $cliDir --nologo -v q `
    -p:SelfContained=$sc @runtime
if ($LASTEXITCODE -ne 0) { throw 'Publikacja CLI nie powiodła się.' }

# Zbędne pliki symboli w publikacji
Get-ChildItem $OutputDir -Filter *.pdb -Recurse -ErrorAction SilentlyContinue | Remove-Item -Force

# Licencja i informacje o komponentach zewnętrznych trafiają do publikacji/instalatora
Copy-Item (Join-Path $root 'LICENSE.md') (Join-Path $OutputDir 'LICENSE.md') -Force
Copy-Item (Join-Path $root 'THIRD-PARTY-NOTICES.md') (Join-Path $OutputDir 'THIRD-PARTY-NOTICES.md') -Force

$exe = Join-Path $OutputDir 'MusicDownloader.exe'
$cli = Join-Path $cliDir 'musicdownloader.exe'
$tools = Join-Path $OutputDir 'tools'
if (-not (Test-Path $exe)) { throw "Brak pliku $exe" }
if (-not (Test-Path $cli)) { throw "Brak pliku $cli" }
foreach ($t in 'yt-dlp.exe', 'ffmpeg.exe', 'ffprobe.exe') {
    if (-not (Test-Path (Join-Path $tools $t))) { throw "Brak narzędzia tools\$t w publikacji" }
}

$total = (Get-ChildItem $OutputDir -Recurse -File | Measure-Object Length -Sum).Sum
Write-Host ("-> Gotowe: {0}  ({1:N1} MB)" -f $OutputDir, ($total / 1MB)) -ForegroundColor Green
Write-Host "   GUI: $exe"
Write-Host "   CLI: $cli"
