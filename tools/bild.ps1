# Спира всеки останал процес на API-то (иначе заключва DLL-ите) и билдва.
# Ползване от корена на хранилището:  .\tools\bild.ps1

Get-Process -Name Pero.Api -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 300

$reshenie = Get-ChildItem (Join-Path $PSScriptRoot '..\backend') -Filter 'Pero.sln*' |
Select-Object -First 1

if (-not $reshenie) {
    Write-Error 'Solution file not found in backend.'
    exit 1
}

dotnet build $reshenie.FullName