# Proveryava kriteriite za gotovnost na Etap 1.
# Pushta se ot korena na hranilishteto:  .\tools\proverka-etap-01.ps1
# Predi tova tryabva da varvi API-to:    .\tools\start.ps1
#
# Saobshteniyata sa na latinica narochno: Windows PowerShell 5.1 chete .ps1
# sas sistemnata kodova stranica i kirilica v niz bez BOM chupi razbora na
# fayla. Imenata na rolite se vzemat ot samoto API, za da nyama nuzhda ot
# kirilski literali tuk.
#
# Skriptat NE dublira integracionnite testove. Tyah gi puska `tools\test.ps1`
# i tam vsyako pravilo e provereno sreshtu TestServer. Tuk se proveryava
# samo onova, koeto TestServer ne mozhe: istinski HTTP s istinski adres na
# vrazkata, bildat, tipovete i azbukite v izhodniya kod.
#
# VNIMANIE: proverkata za 429 izrazhda limita za vhod za tozi adres
# (10 opita na 5 minuti). Vtoro puskane v ramkite na pet minuti shte dade
# 429 na parviya zhe vhod i ostalnite proverki shte padnat bez prichina.
#
# ETAP 11: dobaven e parametar `-Parola`, kakto go imat skriptite ot Etap 5
# natatak. Bez nego skriptat VINAGI pitashe interaktivno - i zatova visneshe
# pri vsyako avtomatichno puskane, a dalgat "pusni proverka-etap-01" se
# prenasyashe desset etapa nared, bez nikoy da vidi zashto.
#   .\tools\proverka-etap-01.ps1 -Parola '...'

param([string]$Parola = '')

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

# ETAP 11, DESETA ZASADA (namerena tuk): `Invoke-WebRequest` v PowerShell 5.1
# DEKODIRA tyaloto po `charset` ot `Content-Type`, a kogato takav nyama, priema
# ISO-8859-1. ASP.NET Core vrashta `application/json` BEZ charset, znachi
# vsyaka kirilitsa v otgovora izliza razvalena - i ako skriptat ya prati obratno
# (napr. ime na rolya), sarvarat ne ya poznava i otkazva s "nyama takava rolya".
#
# Tochno tova darzheshe proverka 4 padnala: greshkata soceshe kam pravilata za
# smyana na rolya, a prichinata beshe v dekodiraneto na otgovora.
#
# Zatova tyaloto se chete ot SUROVIYA potok i se dekodira yavno kato UTF-8.
function Prochetiutf8($otgovor) {
    $potok = $otgovor.RawContentStream

    if ($null -eq $potok) { return [string]$otgovor.Content }

    $potok.Position = 0
    $chetec = New-Object System.IO.StreamReader($potok, [Text.Encoding]::UTF8)

    return $chetec.ReadToEnd()
}

function Zayavka {
    param(
        [string]$adres,
        [string]$metod = 'GET',
        [string]$telo = $null,
        [string]$token = $null
    )

    $zaglavki = @{ Accept = 'application/json' }
    if ($token) { $zaglavki['Authorization'] = 'Bearer ' + $token }

    # Ne $args: tova e avtomatichna promenliva v PowerShell.
    $parametri = @{
        Uri             = $adres
        Method          = $metod
        Headers         = $zaglavki
        UseBasicParsing = $true
        TimeoutSec      = 30
    }

    if ($telo) {
        # ETAP 11, DESETA ZASADA: tyaloto se prashta kato UTF-8 BAYTOVE, ne
        # kato niz. Inache PowerShell 5.1 go prekodira sas sistemnata kodova
        # stranica i kirilitsata stiga do API-to razvalena. Vsichki skriptove
        # ot Etap 5 natatak veche go pravyat taka; tozi ostana nazad.
        $parametri['Body'] = [Text.Encoding]::UTF8.GetBytes($telo)
        $parametri['ContentType'] = 'application/json; charset=utf-8'
    }

    try {
        $o = Invoke-WebRequest @parametri

        return [pscustomobject]@{
            Kod  = [int]$o.StatusCode
            Vid  = [string]$o.Headers['Content-Type']
            Telo = Prochetiutf8 $o
        }
    }
    catch {
        $otg = $_.Exception.Response

        if ($otg) {
            $chetec = New-Object System.IO.StreamReader(
                $otg.GetResponseStream(), [Text.Encoding]::UTF8)

            return [pscustomobject]@{
                Kod  = [int]$otg.StatusCode
                Vid  = [string]$otg.ContentType
                Telo = $chetec.ReadToEnd()
            }
        }

        return [pscustomobject]@{ Kod = 0; Vid = ''; Telo = $_.Exception.Message }
    }
}

# Broyat na vhodovete vazhi za otcheta na 429: limitat e po adres, a ne po
# imeyl, znachi vsyaka proverka predi neya izyazhda ot nego.
$script:vhodove = 0

function Vhod([string]$imeyl, [string]$parola) {
    $script:vhodove++

    $telo = @{ email = $imeyl; password = $parola } | ConvertTo-Json -Compress

    return Zayavka ($api + '/api/auth/login') 'POST' $telo
}

Write-Host ''
Write-Host 'Proverka na Etap 1' -ForegroundColor Cyan
Write-Host ''

$jiv = Zayavka ($api + '/health')

if ($jiv.Kod -eq 0) {
    Write-Host 'API-to ne otgovarya na 7114. Pusni .\tools\start.ps1 i opitaj pak.' -ForegroundColor Red
    exit 1
}

Otchet '1. /health vrashta Healthy' ($jiv.Kod -eq 200 -and $jiv.Telo -match 'Healthy') $jiv.Telo

# --- Paroli ot sreda ili ot vapros -------------------------------------

Write-Host ''
$parola = $Parola

if (-not $parola) {
    Write-Host 'Vsichki testovi profili sa sas sashtata parola (vzh. DbSeeder).' -ForegroundColor DarkGray
    $taen = Read-Host 'Parola na testovite profili' -AsSecureString
    $ukazatel = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($taen)
    $parola = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($ukazatel)
    [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($ukazatel)
}

if ([string]::IsNullOrWhiteSpace($parola)) {
    Write-Host 'Bez parola ne mozhe da se proveri nishto sled vhoda.' -ForegroundColor Red
    exit 1
}

# --- Vhod i dostap ------------------------------------------------------

$vhodAdmin = Vhod 'admin@pero.bg' $parola
$tokenAdmin = ''
$idAdmin = ''

if ($vhodAdmin.Kod -eq 200) {
    $danni = $vhodAdmin.Telo | ConvertFrom-Json
    $tokenAdmin = $danni.accessToken
    $idAdmin = $danni.user.id
}

Otchet '2. Administratorat vliza i poluchava token' `
    ($vhodAdmin.Kod -eq 200 -and $tokenAdmin.Length -gt 20) `
    $vhodAdmin.Kod.ToString()

$vhodUpravitel = Vhod 'upravitel@pero.bg' $parola
$tokenUpravitel = ''
$rolyaUpravitel = ''

if ($vhodUpravitel.Kod -eq 200) {
    $danni = $vhodUpravitel.Telo | ConvertFrom-Json
    $tokenUpravitel = $danni.accessToken
}

# ETAP 11: rolyata se vzema ot ADMIN SPISAKA, a ne ot `user.roles` pri vhoda.
#
# Pri vhoda `roles` vrashta VSICHKI roli na choveka, a ot Etap 9 natatak edin
# sluzhitel mozhe da e i klient - i `[0]` hvashtashe 'Customer', koyato NE e
# admin rolya. Zayavkata posle padashe s `validation_failed` ("nyama takava
# rolya") vmesto s `self_role_change`, i proverkata izglezhdashe kato greshka
# v pravilata, a beshe greshka v skripta.
#
# `/api/users` vrashta po edna rolya na red - tochno onazi, koyato sarvarat
# smyata za admin rolya na tozi chovek.
$spisakZaRolya = Zayavka ($api + '/api/users?search=upravitel') 'GET' $null $tokenAdmin

if ($spisakZaRolya.Kod -eq 200) {
    $redove = ($spisakZaRolya.Telo | ConvertFrom-Json).items

    foreach ($red in @($redove)) {
        if ($red.email -eq 'upravitel@pero.bg') { $rolyaUpravitel = [string]$red.role }
    }
}

$spisak = Zayavka ($api + '/api/users') 'GET' $null $tokenUpravitel

Otchet '3. Upravitelyat poluchava 403 za /api/users' ($spisak.Kod -eq 403) $spisak.Kod.ToString()

# Kriteriy 8 ot plana: posledniyat administrator ne mozhe da si svali
# rolyata. Pri tekushtite pravila go spira self_role_change - izpalnitelyat
# e sashtiyat chovek, komuto se smenya rolyata.
$telo = @{ firstName = $null; lastName = $null; role = $rolyaUpravitel } | ConvertTo-Json -Compress
$smyanaNaSebe = Zayavka ($api + '/api/users/' + $idAdmin) 'PUT' $telo $tokenAdmin

Otchet '4. Administratorat ne mozhe da si smeni rolyata (409)' `
    ($smyanaNaSebe.Kod -eq 409 -and $smyanaNaSebe.Telo -match 'self_role_change') `
    ($smyanaNaSebe.Kod.ToString() + ' ' + $smyanaNaSebe.Telo)

# --- Dnevnik s istinski adres ------------------------------------------

# Tova e proverkata, zaradi koyato IP kolonata ne se tvardi v
# integracionnite testove: TestServer nyama soket i ostavya kolonata prazna.
$dnevnik = Zayavka ($api + '/api/audit?action=auth.login&pageSize=5') 'GET' $null $tokenAdmin
$sAdres = 0

if ($dnevnik.Kod -eq 200) {
    $redove = ($dnevnik.Telo | ConvertFrom-Json).items
    $sAdres = @($redove | Where-Object { $_.ip }).Count
}

Otchet '5. Dnevnikat pazi istinski adres na vrazkata' ($sAdres -gt 0) `
    ('redove s adres: ' + $sAdres)

# --- Falshivo heshirane: vremeto na otgovora ---------------------------

# Vrashta -1, ako ogranichenieto na chestotata se obadi: izmervane na
# vremeto na otkazani zayavki ne znachi nishto, a bez tazi proverka
# rezultatat izglezhda uspeshen - otkazite sa barzi i za dvata sluchaya.
function SrednoMs([string]$imeyl, [string]$parolaZaOpit, [int]$opiti) {
    $obshtoMs = 0.0

    for ($i = 1; $i -le $opiti; $i++) {
        $hronometar = [Diagnostics.Stopwatch]::StartNew()
        $otgovor = Vhod $imeyl $parolaZaOpit
        $hronometar.Stop()

        if ($otgovor.Kod -eq 429) {
            return -1.0
        }

        $obshtoMs += $hronometar.Elapsed.TotalMilliseconds
    }

    return $obshtoMs / $opiti
}

# Nepoznatiyat imeyl minava prez falshivo heshirane, poznatiyat - prez
# istinsko. Predi popravkata v 1.9 parvoto varveshe 3 ms sreshtu 70 za
# vtoroto: otgovorat beshe edin i sasht, no vremeto kazvashe vsichko.
$msPoznat = SrednoMs 'admin@pero.bg' $parola 3
$msNepoznat = SrednoMs 'nyama-takav-profil@pero.bg' $parola 3

if ($msPoznat -lt 0 -or $msNepoznat -lt 0) {
    Otchet '6. Nepoznat imeyl ne otgovarya zabelezhimo po-barzo' $false `
        'limitat za vhod veche e izcherpan za tozi adres - izchakaj pet minuti i pusni pak'
}
else {
    $otnoshenie = 0.0
    if ($msPoznat -gt 0) { $otnoshenie = $msNepoznat / $msPoznat }

    Otchet '6. Nepoznat imeyl ne otgovarya zabelezhimo po-barzo' `
        ($otnoshenie -gt 0.3) `
        ('poznat: ' + [math]::Round($msPoznat) + ' ms, nepoznat: ' +
            [math]::Round($msNepoznat) + ' ms, otnoshenie: ' + [math]::Round($otnoshenie, 2))
}

# --- Ogranichavane na chestotata po istinski adres ---------------------

$opitDoOtkaz = 0
$vhodovePredi = $script:vhodove

for ($i = 1; $i -le 25; $i++) {
    $opit = Vhod ('nyama-' + $i + '@pero.bg') 'Greshna-Parola-999'

    if ($opit.Kod -eq 429) {
        $opitDoOtkaz = $i
        break
    }
}

Otchet '7. Mnogo opiti za vhod ot edin adres davat 429' `
    ($opitDoOtkaz -gt 0) `
    ('otkaz na opit ' + $opitDoOtkaz + ' ot tazi proverka; vhodove predi neya: ' + $vhodovePredi)

# Sled 429 poveche vhodove nyama smisal: limitat e za pet minuti.

# --- Bild, testove, tipove (spira API-to) ------------------------------

Write-Host ''
Write-Host 'Spiram API-to, za da ne zaklyuchva DLL-ite...' -ForegroundColor DarkGray
Get-Process -Name Pero.Api -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 400

$reshenie = Get-ChildItem (Join-Path $koren 'backend') -Filter 'Pero.sln*' | Select-Object -First 1

if ($reshenie) {
    $izhodBild = & dotnet build $reshenie.FullName --nologo 2>&1 | Out-String

    Otchet '8. Beckendat se bildva bez preduprezhdeniya' `
        ($LASTEXITCODE -eq 0 -and $izhodBild -notmatch ': warning ') `
        'vzh. izhoda na dotnet build'

    Write-Host '       Pushtam testovete, tova otnema okolo minuta...' -ForegroundColor DarkGray

    $izhodTest = & dotnet test $reshenie.FullName --nologo 2>&1 | Out-String
    $minali = 0
    $padnali = 0

    # ETAP 11: izhodat na `dotnet test` se chete v DVA formata i po VSICHKI
    # redove, ne samo po parviya.
    #
    # Starata regulyarka tarseshe `succeeded: N` - format, koyto tazi versiya
    # na .NET veche ne pishe. Zatova proverkata otchitashe "minali: 0,
    # padnali: 0" i padashe, makar vsichki testove da minavaha. Osven tova
    # reshenieto ima DVA testovi proekta i vseki pishe svoy red: edno
    # sabiraneto gi broi i dvata, a `-match` varhu cyal niz hvashta samo
    # parviya.
    foreach ($shablon in @('(?i)passed:\s*(\d+)', '(?i)succeeded:\s*(\d+)')) {
        foreach ($sravnenie in [regex]::Matches($izhodTest, $shablon)) {
            $minali += [int]$sravnenie.Groups[1].Value
        }
    }

    foreach ($sravnenie in [regex]::Matches($izhodTest, '(?i)failed:\s*(\d+)')) {
        $padnali += [int]$sravnenie.Groups[1].Value
    }

    Otchet '9. Vsichki testove minavat, i sa poveche ot 20' `
        ($padnali -eq 0 -and $minali -ge 20) `
        ('minali: ' + $minali + ', padnali: ' + $padnali)
}
else {
    Otchet '8. Beckendat se bildva bez preduprezhdeniya' $false 'nyama Pero.sln* v backend'
    Otchet '9. Vsichki testove minavat, i sa poveche ot 20' $false 'nyama reshenie za testvane'
}

$chisto = $true

foreach ($papka in @('storefront', 'admin')) {
    Push-Location (Join-Path $koren ('frontend\' + $papka))
    & npx tsc --noEmit 2>&1 | Out-String | Out-Null
    if ($LASTEXITCODE -ne 0) { $chisto = $false }
    Pop-Location
}

Otchet '10. TypeScript na vitrinata i panela e chist' $chisto 'npx tsc --noEmit'

# --- Smeseni azbuki v identifikatori -----------------------------------

# Identifikator, v koyto edna bukva e kirilska (naprimer latinskoto "e",
# napisano s kirilsko), kompilira chisto i se namira samo kogato potarsish
# imeto i ne go otkriesh. Zatova se tarsi s regulyarno izrazhenie: duma, v
# koyato ima i latinica, i kirilica. Primer narochno nyama - toy sam bi bil
# nahodka za tazi proverka, kogato edin den obhvatat se razshiri.
$smeseni = New-Object System.Collections.Generic.List[string]
$shablon = [regex]'[A-Za-z\u0400-\u04FF_]+'

# Samo papkite s izhoden kod: obhozhdane na celiya koren minava prez
# node_modules i otnema minuti za nishto.
$papki = @(
    'backend\src', 'backend\tests',
    'frontend\admin\src', 'frontend\storefront\src', 'frontend\shared\src'
)

$faylove = foreach ($papka in $papki) {
    $palen = Join-Path $koren $papka

    if (Test-Path $palen) {
        Get-ChildItem -Path $palen -Recurse -File |
            Where-Object { $_.Extension -eq '.cs' -or $_.Extension -eq '.ts' -or $_.Extension -eq '.tsx' } |
            Where-Object { $_.FullName -notmatch '\\(bin|obj|node_modules|dist)\\' }
    }
}

foreach ($fayl in $faylove) {
    $nomer = 0

    foreach ($red in [IO.File]::ReadAllLines($fayl.FullName, [Text.Encoding]::UTF8)) {
        $nomer++

        foreach ($sreshtane in $shablon.Matches($red)) {
            $duma = $sreshtane.Value

            if ($duma -match '[A-Za-z]' -and $duma -match '[\u0400-\u04FF]') {
                $otnositelen = $fayl.FullName.Substring($koren.Length + 1)
                $smeseni.Add($otnositelen + ':' + $nomer + '  ' + $duma)
            }
        }
    }
}

Otchet '11. Nyama identifikatori sas smeseni azbuki' ($smeseni.Count -eq 0) `
    ('namereni: ' + $smeseni.Count)

if ($smeseni.Count -gt 0) {
    foreach ($nahodka in $smeseni | Select-Object -First 20) {
        Write-Host ('       ' + $nahodka) -ForegroundColor DarkGray
    }
}

# --- Dokumentaciya ------------------------------------------------------

$dokumenti = @(
    @{ Pat = 'docs\api.md'; Dumi = @('/api/users', '/api/audit', 'accept-invite', '429') },
    @{ Pat = 'docs\erd.md'; Dumi = @('AuditLogs', 'RefreshTokens', 'EmailOutbox') },
    @{ Pat = 'docs\dnevnik.md'; Dumi = @('etap-01-potrebiteli', 'etap-01') },
    @{ Pat = 'docs\plan.md'; Dumi = @('etap-01-potrebiteli', 'etap-01') }
)

$lipsvashti = New-Object System.Collections.Generic.List[string]

foreach ($dokument in $dokumenti) {
    $palen = Join-Path $koren $dokument.Pat

    if (-not (Test-Path $palen)) {
        $lipsvashti.Add($dokument.Pat + ' (nyama takav fayl)')
        continue
    }

    $sadarzhanie = [IO.File]::ReadAllText($palen, [Text.Encoding]::UTF8)

    # Dostatachno e edna ot dumite da e tam: imenata na etapite se pishat
    # po razlichen nachin na razlichni mesta.
    $namerena = $false

    foreach ($duma in $dokument.Dumi) {
        if ($sadarzhanie -match [regex]::Escape($duma)) { $namerena = $true }
    }

    if (-not $namerena) {
        $lipsvashti.Add($dokument.Pat + ' (nyama nito edna ot: ' + ($dokument.Dumi -join ', ') + ')')
    }
}

Otchet '12. Dokumentaciyata e dopalnena za Etap 1' ($lipsvashti.Count -eq 0) `
    ($lipsvashti -join '; ')

# --- Kray ---------------------------------------------------------------

Write-Host ''
$cvyat = 'Green'
if ($script:uspeh -ne $script:obshto) { $cvyat = 'Red' }
Write-Host ('Rezultat: ' + $script:uspeh + ' ot ' + $script:obshto) -ForegroundColor $cvyat
Write-Host 'API-to e spryano. Pusni .\tools\start.ps1, za da prodalzhish rabota.' -ForegroundColor DarkGray
Write-Host ''

if ($script:uspeh -ne $script:obshto) { exit 1 }
