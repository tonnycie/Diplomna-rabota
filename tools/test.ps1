# Спира API-то и пуска всички тестове.
# Работещият Pero.Api заключва DLL-ите на Domain, Application и Infrastructure,
# и билдът на Pero.Api пада с MSB3027 — а тогава минават само unit тестовете,
# защото те не зависят от него. Затова спирането е вътре в скрипта, вместо да
# се помни.
# Ползване от корена на хранилището:  .\tools\test.ps1

$koren = Split-Path $PSScriptRoot -Parent

Get-Process -Name Pero.Api -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 300

$reshenie = Get-ChildItem (Join-Path $koren 'backend') -Filter 'Pero.sln*' |
Select-Object -First 1

if (-not $reshenie) {
    Write-Error 'Solution file not found in backend.'
    exit 1
}

dotnet test $reshenie.FullName

if ($LASTEXITCODE -ne 0) {
    Write-Host ''
    Write-Host 'Testovete ne minaha.' -ForegroundColor Red
    exit $LASTEXITCODE
}

Write-Host ''
Write-Host 'Vsichki testove minaha.' -ForegroundColor Green
