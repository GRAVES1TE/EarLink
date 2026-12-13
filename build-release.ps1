$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $root

$env:DOTNET_ROOT = "$env:USERPROFILE\.dotnet"
$dotnet = "$env:USERPROFILE\.dotnet\dotnet.exe"
if (-not (Test-Path $dotnet)) {
    $dotnet = "dotnet"
}

Write-Host "==> 1/4 Запуск тестов (Release)..." -ForegroundColor Cyan
& $dotnet test -c Release
if ($LASTEXITCODE -ne 0) { throw "Тесты не прошли." }

$appOut = Join-Path $root "dist\EarLink-app-win-x64"
$installerAssets = Join-Path $root "src\EarLink.Installer\Assets"
$payloadZip = Join-Path $installerAssets "payload.zip"
$installerOut = Join-Path $root "dist\installer-build"
$finalSetup = Join-Path $root "dist\EarLinkSetup.exe"

if (Test-Path $appOut) { Remove-Item -Recurse -Force $appOut }
if (Test-Path $installerOut) { Remove-Item -Recurse -Force $installerOut }
New-Item -ItemType Directory -Force $installerAssets | Out-Null
if (Test-Path $payloadZip) { Remove-Item -Force $payloadZip }

Write-Host "==> 2/4 Публикация EarLink (ReadyToRun, без SingleFile для мгновенного старта)..." -ForegroundColor Cyan
& $dotnet publish "src\EarLink.App\EarLink.App.csproj" `
    -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=false `
    -p:PublishReadyToRun=true `
    -p:DebugType=none `
    -p:DebugSymbols=false `
    -p:SatelliteResourceLanguages=ru `
    -o $appOut
if ($LASTEXITCODE -ne 0) { throw "Ошибка публикации EarLink.App." }

Write-Host "==> 3/4 Упаковка payload.zip..." -ForegroundColor Cyan
Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.IO.Compression.ZipFile]::CreateFromDirectory($appOut, $payloadZip, [System.IO.Compression.CompressionLevel]::Optimal, $false)
$zipMb = [math]::Round((Get-Item $payloadZip).Length / 1MB, 1)
Write-Host "    payload.zip: $zipMb MB"

Write-Host "==> 4/4 Сборка EarLinkSetup.exe..." -ForegroundColor Cyan
& $dotnet publish "src\EarLink.Installer\EarLink.Installer.csproj" `
    -c Release `
    -p:DebugType=none `
    -p:DebugSymbols=false `
    -o $installerOut
if ($LASTEXITCODE -ne 0) { throw "Ошибка сборки EarLink.Installer." }

Copy-Item (Join-Path $installerOut "EarLinkSetup.exe") $finalSetup -Force
Remove-Item -Recurse -Force $installerOut
Remove-Item -Force $payloadZip

$setupMb = [math]::Round((Get-Item $finalSetup).Length / 1MB, 1)
$hash = (Get-FileHash $finalSetup -Algorithm SHA256).Hash
Write-Host ""
Write-Host "Готово: $finalSetup ($setupMb MB)" -ForegroundColor Green
Write-Host "SHA-256: $hash" -ForegroundColor DarkGray
