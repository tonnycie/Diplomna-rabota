# Спира API-то и пуска всички тестове.
# Работещият Pero.Api заключва DLL-ите на Domain, Application и Infrastructure,
# и билдът на Pero.Api пада с MSB3027 — а тогава минават само unit тестовете,
# защото те не зависят от него. Затова спирането е вътре в скрипта, вместо да
# се помни.
# Ползване от корена на хранилището:  .\tools\test.ps1

# Кирилицата в конзолата на Windows излиза като въпросителни знаци, ако
# изходната кодова страница не е UTF-8 — а логовете на API-то са на български.
# Записаният файл в logs/ винаги е UTF-8; това оправя само екрана.
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8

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
