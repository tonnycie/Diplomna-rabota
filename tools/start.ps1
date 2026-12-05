# Пуска липсващите процеси: API (7114), витрина (5173), панел (5174).
# Вече работещите се прескачат, за да не се сблъскват портовете.
# Ползване от корена на хранилището:  .\tools\start.ps1

# Кирилицата в конзолата на Windows излиза като въпросителни знаци, ако
# изходната кодова страница не е UTF-8 — а логовете на API-то са на български.
# Записаният файл в logs/ винаги е UTF-8; това оправя само екрана.
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8

$koren = Split-Path $PSScriptRoot -Parent

function Zaet([int]$port) {
    [bool](Get-NetTCPConnection -State Listen -LocalPort $port -ErrorAction SilentlyContinue)
}

function Pusni([string]$papka, [string]$komanda) {
    $podgotovka = '[Console]::OutputEncoding = [System.Text.Encoding]::UTF8'

    Start-Process powershell -ArgumentList '-NoExit', '-Command', `
        "$podgotovka; Set-Location '$papka'; $komanda"
}

# Чака порта да започне да слуша. Фиксираните три секунди не стигат, когато
# dotnet run първо довършва билда, после прилага миграции и накрая Hangfire
# си създава таблиците — и тогава проверката гърми не защото нещо е счупено,
# а защото е дошла по-рано.
function Pochakay([int]$port, [int]$sekundi = 90) {
    $krai = (Get-Date).AddSeconds($sekundi)

    while ((Get-Date) -lt $krai) {
        if (Zaet $port) {
            return $true
        }

        Start-Sleep -Milliseconds 500
    }

    return $false
}

if (Zaet 7114) {
    Write-Host 'API already running on 7114'
}
else {
    Get-Process -Name Pero.Api -ErrorAction SilentlyContinue | Stop-Process -Force
    Start-Sleep -Milliseconds 300
    Pusni "$koren\backend" 'dotnet run --project src\Pero.Api --launch-profile https'

    Write-Host 'Waiting for API on 7114...'

    if (Pochakay 7114) {
        Write-Host 'API is up on 7114' -ForegroundColor Green
    }
    else {
        Write-Host 'API did not come up in 90s. Check the API window for the error.' -ForegroundColor Red
    }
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