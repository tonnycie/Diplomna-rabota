# Пуска липсващите процеси: API (7114), витрина (5173), панел (5174).
# Вече работещите се прескачат, за да не се сблъскват портовете.
# Ползване от корена на хранилището:  .\tools\start.ps1

$koren = Split-Path $PSScriptRoot -Parent

function Zaet([int]$port) {
    [bool](Get-NetTCPConnection -State Listen -LocalPort $port -ErrorAction SilentlyContinue)
}

function Pusni([string]$papka, [string]$komanda) {
    Start-Process powershell -ArgumentList '-NoExit', '-Command', "Set-Location '$papka'; $komanda"
}

if (Zaet 7114) {
    Write-Host 'API already running on 7114'
}
else {
    Get-Process -Name Pero.Api -ErrorAction SilentlyContinue | Stop-Process -Force
    Start-Sleep -Milliseconds 300
    Pusni "$koren\backend" 'dotnet run --project src\Pero.Api --launch-profile https'
    Start-Sleep -Seconds 3
}

if (Zaet 5173) {
    Write-Host 'Storefront already running on 5173'
}
else {
    Pusni "$koren\frontend\storefront" 'npm run dev'
}

if (Zaet 5174) {
    Write-Host 'Admin already running on 5174'
}
else {
    Pusni "$koren\frontend\admin" 'npm run dev'
}