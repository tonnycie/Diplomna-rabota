# Проверява критериите за готовност на Етап 0.
# Пуска се от корена на хранилището:  .\tools\proverka-etap-00.ps1
# Преди това трябва да върви API-то:  .\tools\start.ps1
#
# Съобщенията са на латиница нарочно: Windows PowerShell 5.1 чете .ps1 със
# системната кодова страница и кирилица в низ без BOM чупи разбора на файла.
# Кирилицата, която наистина е нужна, се строи от кодове на знаци.

[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$koren = Split-Path $PSScriptRoot -Parent
$api = 'https://localhost:7114'

$script:uspeh = 0
$script:obshto = 0

function Otchet([string]$ime, [bool]$dobre, [string]$detayl = '') {
    $script:obshto++
    if ($dobre) {
        $script:uspeh++
        Write-Host ('  OK   ' + $ime) -ForegroundColor Green
    }
    else {
        Write-Host ('  NE   ' + $ime) -ForegroundColor Red
        if ($detayl) { Write-Host ('       ' + $detayl) -ForegroundColor DarkGray }
    }
}

function Zayavka([string]$adres, [string]$metod = 'GET', [string]$telo = $null) {
    try {
        if ($telo) {
            $o = Invoke-WebRequest -Uri $adres -Method $metod -Body $telo `
                -ContentType 'application/json' -UseBasicParsing -TimeoutSec 20
        }
        else {
            $o = Invoke-WebRequest -Uri $adres -Method $metod -UseBasicParsing -TimeoutSec 20
        }

        return [pscustomobject]@{
            Kod  = [int]$o.StatusCode
            Vid  = [string]$o.Headers['Content-Type']
            Telo = [string]$o.Content
        }
    }
    catch {
        $otg = $_.Exception.Response

        if ($otg) {
            $chetec = New-Object System.IO.StreamReader($otg.GetResponseStream())
            return [pscustomobject]@{
                Kod  = [int]$otg.StatusCode
                Vid  = [string]$otg.ContentType
                Telo = $chetec.ReadToEnd()
            }
        }

        return [pscustomobject]@{ Kod = 0; Vid = ''; Telo = $_.Exception.Message }
    }
}

Write-Host ''
Write-Host 'Proverka na Etap 0' -ForegroundColor Cyan
Write-Host ''

# --- API ---------------------------------------------------------------

$jiv = Zayavka ($api + '/health')

if ($jiv.Kod -eq 0) {
    Write-Host 'API-to ne otgovarya na 7114. Pusni .\tools\start.ps1 i opitaj pak.' -ForegroundColor Red
    exit 1
}

Otchet '1. /health vrashta Healthy' ($jiv.Kod -eq 200 -and $jiv.Telo -match 'Healthy') $jiv.Telo

$chetiristotin = Zayavka ($api + '/api/nyama-takyv-adres')
Otchet '2. Nepoznat adres: 404 + ProblemDetails s traceId' `
($chetiristotin.Kod -eq 404 -and $chetiristotin.Vid -match 'problem\+json' -and $chetiristotin.Telo -match 'traceId') `
($chetiristotin.Kod.ToString() + ' ' + $chetiristotin.Vid)

$greshenVhod = Zayavka ($api + '/api/auth/login') 'POST' '{"email":"nyama@pero.bg","password":"GreshnaParola1!"}'
Otchet '3. Gresheni danni za vhod: 401, bez stack trace' `
($greshenVhod.Kod -eq 401 -and $greshenVhod.Telo -notmatch 'at Pero\.') `
    $greshenVhod.Kod.ToString()

$panel = Zayavka ($api + '/hangfire')
Otchet '4. Hangfire bez token: 401' ($panel.Kod -eq 401) $panel.Kod.ToString()

$nachalna = Zayavka ($api + '/')
Otchet '5. Nachalna stranica: HTML s h1 i Organization JSON-LD' `
($nachalna.Kod -eq 200 -and $nachalna.Telo -match '<h1' -and `
        $nachalna.Telo -match 'application/ld\+json' -and $nachalna.Telo -match 'Organization') `
    $nachalna.Kod.ToString()

$roboti = Zayavka ($api + '/robots.txt')
Otchet '6. /robots.txt se otdava' ($roboti.Kod -eq 200) $roboti.Kod.ToString()

$karta = Zayavka ($api + '/sitemap.xml')
Otchet '7. /sitemap.xml se otdava' ($karta.Kod -eq 200) $karta.Kod.ToString()

# Do Etap 3 menyuto idvashe ot struktura v koda i tazi proverka iskashe devet
# zapisa. Sega sadarzhanieto idva ot kategoriite, znachi broyat zavisi ot
# bazata: zakovan broi bi padal pri vsyaka promyana, bez da e otkril greshka.
# Tuk se proveryava samo che kraynata tochka raboti i vrashta masiv;
# sadarzhanieto e v proverka-etap-03.ps1.
$menu = Zayavka ($api + '/api/navigation/menu')
$menuEMasiv = ($menu.Kod -eq 200) -and ($null -ne $menu.Telo) -and
    ($menu.Telo.TrimStart().StartsWith('['))
Otchet '8. Menyuto otgovarya s masiv' $menuEMasiv ('kod: ' + $menu.Kod)

# "ПИСАЛКА" с главни букви — проверява, че сравнението на кирилица работи,
# тоест че InvariantGlobalization = false е останало изключено.
$duma = -join ([int[]](0x041F, 0x0418, 0x0421, 0x0410, 0x041B, 0x041A, 0x0410) |
    ForEach-Object { [char]$_ })

# Ot Etap 7 adresat e /api/catalog/suggest i dannite sa istinski: zaglushkata
# TemporaryCatalog otpadna. Zatova i tvardenieto e drugo. Predi to beshe
# "total > 0" i to minavashe samo zashtoto zaglushkata vinagi sadarzhashe
# dumata - varhu prazna rabotna baza shteshe da pada bez prichina.
# Sega se proveryava SAMOTO sravnenie: edna i sashta duma s glavni i s malki
# bukvi tryabva da dade EDNAKAV rezultat. Silnata forma na tova tvardenie -
# che sashtestvuvasht produkt se namira - e v proverka-etap-07.ps1, kadeto
# skriptat sam sazdava produkta.
$malki = $duma.ToLowerInvariant()

$sGlavni = Zayavka ($api + '/api/catalog/suggest?q=' + [uri]::EscapeDataString($duma))
$sMalki = Zayavka ($api + '/api/catalog/suggest?q=' + [uri]::EscapeDataString($malki))

$broyGlavni = -1
$broyMalki = -2

if ($sGlavni.Kod -eq 200) {
    $broyGlavni = @(($sGlavni.Telo | ConvertFrom-Json).products).Count
}

if ($sMalki.Kod -eq 200) {
    $broyMalki = @(($sMalki.Telo | ConvertFrom-Json).products).Count
}

Otchet '9. Kirilicata se sravnyava bez oglej na regista' ($broyGlavni -eq $broyMalki) `
    ('glavni: ' + $broyGlavni + ' malki: ' + $broyMalki)

# --- Вход като администратор -------------------------------------------

Write-Host ''
$taen = Read-Host 'Parola na admin@pero.bg (Enter za propuskane)' -AsSecureString
$ukazatel = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($taen)
$parola = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($ukazatel)
[Runtime.InteropServices.Marshal]::ZeroFreeBSTR($ukazatel)

# "Администратор" по кодове на знаци, по същата причина като по-горе.
$rolyaAdmin = -join ([int[]](0x0410, 0x0434, 0x043C, 0x0438, 0x043D, 0x0438, 0x0441,
        0x0442, 0x0440, 0x0430, 0x0442, 0x043E, 0x0440) | ForEach-Object { [char]$_ })

if ([string]::IsNullOrWhiteSpace($parola)) {
    Otchet '10. Vhod kato administrator' $false 'propusnato - nyamashe parola'
}
else {
    $telo = @{ email = 'admin@pero.bg'; password = $parola } | ConvertTo-Json -Compress
    $vhod = Zayavka ($api + '/api/auth/login') 'POST' $telo
    $roli = @()
    if ($vhod.Kod -eq 200) { $roli = ($vhod.Telo | ConvertFrom-Json).user.roles }
    Otchet '10. Vhod kato administrator vrashta rolyata mu' `
    ($vhod.Kod -eq 200 -and ($roli -contains $rolyaAdmin)) `
    ($vhod.Kod.ToString() + ' ' + ($roli -join ', '))
}

$parola = $null

# --- Билд и типове (спира API-то) --------------------------------------

Write-Host ''
Write-Host 'Spiram API-to, za da ne zaklyuchva DLL-ite...' -ForegroundColor DarkGray
Get-Process -Name Pero.Api -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 400

$reshenie = Get-ChildItem (Join-Path $koren 'backend') -Filter 'Pero.sln*' | Select-Object -First 1

if ($reshenie) {
    $izhodBild = & dotnet build $reshenie.FullName --nologo 2>&1 | Out-String
    Otchet '11. Beckendat se bildva bez preduprezhdeniya' `
    ($LASTEXITCODE -eq 0 -and $izhodBild -notmatch ': warning ') `
        'vzh. izhoda na dotnet build'
}
else {
    Otchet '11. Beckendat se bildva bez preduprezhdeniya' $false 'nyama Pero.sln* v backend'
}

$chisto = $true

foreach ($papka in @('storefront', 'admin')) {
    Push-Location (Join-Path $koren ('frontend\' + $papka))
    & npx tsc --noEmit 2>&1 | Out-String | Out-Null
    if ($LASTEXITCODE -ne 0) { $chisto = $false }
    Pop-Location
}

Otchet '12. TypeScript na vitrinata i panela e chist' $chisto 'npx tsc --noEmit'

# --- Край ---------------------------------------------------------------

Write-Host ''
$cvyat = 'Green'
if ($script:uspeh -ne $script:obshto) { $cvyat = 'Red' }
Write-Host ('Rezultat: ' + $script:uspeh + ' ot ' + $script:obshto) -ForegroundColor $cvyat
Write-Host 'API-to e spryano. Pusni .\tools\start.ps1, za da prodalzhish rabota.' -ForegroundColor DarkGray
Write-Host ''

if ($script:uspeh -ne $script:obshto) { exit 1 }