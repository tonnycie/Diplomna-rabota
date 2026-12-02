# Създава нова миграция. Спира API-то преди това по същата причина като
# tools\test.ps1 — работещият процес заключва DLL-ите.
# Ползване от корена на хранилището:
#   .\tools\migraciya.ps1 M0003_EmailOutbox

param(
    [Parameter(Mandatory = $true)]
    [string]$Ime
)

$koren = Split-Path $PSScriptRoot -Parent

Get-Process -Name Pero.Api -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 300

Push-Location (Join-Path $koren 'backend')

try {
    # dotnet ef вдига приложението, за да го попита за модела — затова минава
    # и сеедът на работната база и отнема към минута.
    dotnet ef migrations add $Ime `
        --project src\Pero.Infrastructure `
        --startup-project src\Pero.Api `
        --output-dir Persistence\Migrations

    if ($LASTEXITCODE -ne 0) {
        Write-Host ''
        Write-Host "Migraciyata $Ime ne beshe sazdadena." -ForegroundColor Red
        exit $LASTEXITCODE
    }

    Write-Host ''
    Write-Host "Migraciya $Ime e sazdadena." -ForegroundColor Green
    Write-Host 'Prilaga se pri sledvashtoto startirane na API-to.'
}
finally {
    Pop-Location
}
