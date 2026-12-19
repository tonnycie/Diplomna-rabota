# Pusni API-to (tools\start.ps1 ili dotnet run) i izpalni:
#   .\tools\proverka-etap-10.ps1
#
# Skriptat iska parolata na testovite profili, zashtoto vliza kato
# administrator, za da pipne praga za bezplatna dostavka i statusa na edin
# produkt.
#   .\tools\proverka-etap-10.ps1 -Parola '...'
#
# Vsichko, koeto sazdava, nosi `p10` v imeyla, i se trie i PREDI, i SLED
# puska. Klientskite profili i kolichkite se triyat PREZ BAZATA: nyama krayna
# tochka, koyato trie klient (Etap 24), a kolichkite padat po kaskada s nego.
#
# Kray na proverkite po HTTP skriptat SPIRA Pero.Api: inache bildat pada s
# MSB3027, zashtoto varvyashtiyat process darzhi DLL-ite.
#
# Skriptat e CHISTA LATINICA. PowerShell 5.1 chete `.ps1` sas sistemnata
# kodova stranica, a ne UTF-8: kirilitsa, napisana direktno tuk, stiga do
# API-to razvalena. Zatova kirilskite dumi se sglobyavat ot kodove (`Duma`).
#
# ZASADA 7 (Etap 9): imenata na promenlivi NE razlichavat regista. Zatova
# globalnite tuk nosyat opisatelno ime (`$IME_NA_FIRMATA`), a ne duma, koyato
# bi mogla da e i parametar.

param([string]$Parola = '')

[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$hranilishte = Split-Path $PSScriptRoot -Parent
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

# Kolichkata na gost zhivee v biskvitka, znachi zayavkite iskat sesiya.
# `-WebSession` pazi biskvitkite mezhdu zayavkite - tochno kakvoto pravi
# brauzarat, i tochno tova, koeto skriptite na predishnite etapi nyamaha
# nuzhda da pravyat.
function NovaSesiya {
    return (New-Object Microsoft.PowerShell.Commands.WebRequestSession)
}

function Zayavka {
    param(
        [string]$adres,
        [string]$metod = 'GET',
        [string]$telo = $null,
        [string]$token = $null,
        $sesiya = $null,
        [string]$priemi = 'application/json'
    )

    $zaglavki = @{ Accept = $priemi }
    if ($token) { $zaglavki['Authorization'] = 'Bearer ' + $token }

    $parametri = @{
        Uri                = $adres
        Method             = $metod
        Headers            = $zaglavki
        UseBasicParsing    = $true
        TimeoutSec         = 90
        MaximumRedirection = 0
        ErrorAction        = 'Stop'
    }

    if ($sesiya) { $parametri['WebSession'] = $sesiya }

    if ($telo) {
        $parametri['Body'] = [Text.Encoding]::UTF8.GetBytes($telo)
        $parametri['ContentType'] = 'application/json; charset=utf-8'
    }

    try {
        $o = Invoke-WebRequest @parametri

        return [pscustomobject]@{ Kod = [int]$o.StatusCode; Telo = [string]$o.Content }
    }
    catch {
        $otg = $_.Exception.Response

        if ($otg) {
            $tyalo = ''

            try {
                $chetec = New-Object System.IO.StreamReader($otg.GetResponseStream())
                $tyalo = $chetec.ReadToEnd()
            }
            catch { }

            return [pscustomobject]@{ Kod = [int]$otg.StatusCode; Telo = $tyalo }
        }

        return [pscustomobject]@{ Kod = 0; Telo = $_.Exception.Message }
    }
}

function Json($obekt) { return ($obekt | ConvertTo-Json -Depth 8 -Compress) }

function Duma([int[]]$kodove) { return (-join ($kodove | ForEach-Object { [char]$_ })) }

function Kod([string]$tyalo) {
    if (-not $tyalo) { return '' }
    try { return [string]($tyalo | ConvertFrom-Json).code } catch { return '' }
}

function Obekt([string]$tyalo) {
    if (-not $tyalo) { return $null }
    try { return ($tyalo | ConvertFrom-Json) } catch { return $null }
}

function Tekst([string]$otnositelen) {
    $pat = Join-Path $hranilishte $otnositelen
    if (-not (Test-Path $pat)) { return '' }
    return [IO.File]::ReadAllText($pat, [Text.Encoding]::UTF8)
}

# ZASADA 8 na PowerShell (namerena tuk): funkciya, koyato VRASHTA masiv s EDIN
# element, go RAZGAZHDA do samiya obekt - i `.Count` varhu rezultata izliza
# PRAZNO, ne 1. Masiv s tri elementa minava, masiv s edin - ne.
#
# Tova e drugata strana na zasada 6 (Etap 8): tam ConvertFrom-Json razgazhdashe
# vhoda, tuk `return` razgazhda IZHODA. Vodeshtata zapetaya pravi masiv OT
# masiva, konveyerat vadi edno nivo, i ostava originalniyat masiv.
#
# Parviyat pusk padna s tri proverki, vsichkite zashtoto kolichkata imashe
# TOCHNO EDIN red. Greshkata soceshe kam biskvitkata (kolichkata izglezhdashe
# prazna), a prichinata beshe v `return`.
function KatoSpisak($stoynost) {
    if ($null -eq $stoynost) { return , @() }
    return , [object[]]$stoynost
}

Write-Host ''
Write-Host 'Etap 10 - kolichka: gost, slivane, cena, nalichnost, prag' -ForegroundColor Cyan
Write-Host ''

$parola = $Parola

if (-not $parola) {
    $taen = Read-Host 'Parola na testovite profili' -AsSecureString
    $ukazatel = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($taen)
    $parola = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($ukazatel)
    [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($ukazatel)
}

if ([string]::IsNullOrWhiteSpace($parola)) {
    Write-Host 'Bez parola proverkite za praga i statusa nyamat smisal.' -ForegroundColor Red
    exit 1
}

function Token([string]$imeyl, [string]$tayna) {
    $vhod = Zayavka ($api + '/api/auth/login') 'POST' (Json @{ email = $imeyl; password = $tayna })

    if ($vhod.Kod -eq 200) { return [string](Obekt $vhod.Telo).accessToken }

    return ''
}

$adminToken = Token 'admin@pero.bg' $parola

if (-not $adminToken) {
    Write-Host 'Vhodat kato administrator ne stana.' -ForegroundColor Red
    exit 1
}

$PREFIKS = 'p10'
$KLIENTSKA_PAROLA = 'Klient-Parola-10!'

$IME = Duma @(0x0418, 0x0432, 0x0430, 0x043D)
$FAMILIYA = Duma @(0x0418, 0x0432, 0x0430, 0x043D, 0x043E, 0x0432)
$ZA_MARIYA = Duma @(0x0417, 0x0430, 0x0020, 0x041C, 0x0430, 0x0440, 0x0438, 0x044F)
$ZA_IVAN = Duma @(0x0417, 0x0430, 0x0020, 0x0418, 0x0432, 0x0430, 0x043D)

# --- Pochistvane --------------------------------------------------------

function Pochisti {
    $zayavka = @(
        "DELETE FROM CartItems WHERE CartId IN (SELECT Id FROM Carts WHERE UserId IN (SELECT Id FROM Users WHERE Email LIKE '$PREFIKS-%'));",
        "DELETE FROM Carts WHERE UserId IN (SELECT Id FROM Users WHERE Email LIKE '$PREFIKS-%');",
        "DELETE FROM CustomerAddresses WHERE UserId IN (SELECT Id FROM Users WHERE Email LIKE '$PREFIKS-%');",
        "DELETE FROM UserRoles WHERE UserId IN (SELECT Id FROM Users WHERE Email LIKE '$PREFIKS-%');",
        "DELETE FROM RefreshTokens WHERE UserId IN (SELECT Id FROM Users WHERE Email LIKE '$PREFIKS-%');",
        "DELETE FROM AuditLogs WHERE UserEmail LIKE '$PREFIKS-%';",
        "DELETE FROM EmailOutbox WHERE [To] LIKE '$PREFIKS-%';",
        "DELETE FROM Users WHERE Email LIKE '$PREFIKS-%';",
        "DELETE FROM CartItems WHERE CartId IN (SELECT Id FROM Carts WHERE UserId IS NULL);",
        "DELETE FROM Carts WHERE UserId IS NULL;"
    ) -join ' '

    & sqlcmd -S localhost -d PeroDb -E -I -Q $zayavka | Out-Null
}

function Edno([string]$zayavka) {
    $red = & sqlcmd -S localhost -d PeroDb -E -I -h -1 -W -Q ("SET NOCOUNT ON; " + $zayavka)

    return ($red | Where-Object { $_ -and $_.Trim() -ne '' } | Select-Object -First 1)
}

function BroyKolichki([string]$uslovie = '1=1') {
    $chislo = 0
    [void][int]::TryParse((Edno "SELECT COUNT(*) FROM Carts WHERE $uslovie"), [ref]$chislo)

    return $chislo
}

Write-Host 'Pochistvane sled predishen pusk...' -ForegroundColor DarkGray
Pochisti

# --- Produktite ---------------------------------------------------------
# Skriptat NE sazdava produkti: vzima gi ot bazata, kakto proverkite na Etap 8.
# Prichinata e sashtata - predmetat tuk e KOLICHKATA, a ne vavezhdaneto.

# `Status` se pazi kato NIZ, ne kato chislo (reshenie ot domeyn modela: chislo
# pravi dnevnika nechetim, a vmakvane na stoynost v sredata na enum-a tiho
# smenya znachenieto na veche zapisanite redove). Zatova sravnenieto e
# 'Published' / 'Hidden', a ne 1 / 2. Parviyat pusk na skripta tarseshe po
# chislo i ne namirashe NISHTO - bez da kazhe zashto.
$variantEf = Edno @"
SELECT TOP 1 CAST(v.Id AS NVARCHAR(50))
FROM ProductVariants v
JOIN Products p ON p.Id = v.ProductId
WHERE p.Status = 'Published' AND v.IsActive = 1 AND v.Stock >= 3
ORDER BY v.Price DESC
"@

$variantEvtin = Edno @"
SELECT TOP 1 CAST(v.Id AS NVARCHAR(50))
FROM ProductVariants v
JOIN Products p ON p.Id = v.ProductId
WHERE p.Status = 'Published' AND v.IsActive = 1 AND v.Stock >= 1
ORDER BY v.Price ASC
"@

$variantIzcherpan = Edno @"
SELECT TOP 1 CAST(v.Id AS NVARCHAR(50))
FROM ProductVariants v
JOIN Products p ON p.Id = v.ProductId
WHERE p.Status = 'Published' AND v.IsActive = 1 AND v.Stock = 0
"@

$variantSvalen = Edno @"
SELECT TOP 1 CAST(v.Id AS NVARCHAR(50))
FROM ProductVariants v
JOIN Products p ON p.Id = v.ProductId
WHERE p.Status = 'Hidden'
"@

if (-not $variantEf -or -not $variantEvtin -or $variantEf -eq $variantEvtin) {
    Write-Host 'V bazata nyama dva razlichni publikuvani varianta v nalichnost.' -ForegroundColor Red
    Get-Process -Name Pero.Api -ErrorAction SilentlyContinue | Stop-Process -Force
    exit 1
}

$produktEf = Edno "SELECT CAST(ProductId AS NVARCHAR(50)) FROM ProductVariants WHERE Id = '$variantEf'"
# InvariantCulture: sqlcmd varshta chisloto s desetichna TOCHKA, a
# `[decimal]` go chete sas sistemnata kultura. Pri balgarski locale "100.00"
# stava 10000 - greshka, koyato bi se vidyala chak v sravnenieto na cenite.
$cenaEf = [decimal]::Parse(
    (Edno "SELECT CAST(Price AS NVARCHAR(50)) FROM ProductVariants WHERE Id = '$variantEf'"),
    [Globalization.CultureInfo]::InvariantCulture)

$produktEvtin = Edno "SELECT CAST(ProductId AS NVARCHAR(50)) FROM ProductVariants WHERE Id = '$variantEvtin'"

# Nito edin produkt v seed-a ne pozvolyava gravirane: vavezhdaneto mu e rabota
# na targoveca, ne na seed-a. Skriptat go VKLYUCHVA za edin produkt i go
# varshta v kraya - sashto kakto pravi sas statusa i cenata. Predmetat e
# kolichkata, ne vavezhdaneto.
$graviranePredi = Edno "SELECT CAST(EngravingAllowed AS NVARCHAR(5)) FROM Products WHERE Id = '$produktEf'"
$graviranePrediEvtin = Edno "SELECT CAST(EngravingAllowed AS NVARCHAR(5)) FROM Products WHERE Id = '$produktEvtin'"

& sqlcmd -S localhost -d PeroDb -E -I -Q @"
UPDATE Products SET EngravingAllowed = 1, EngravingMaxChars = 26, EngravingPrice = 12.00, EngravingExtraDays = 2 WHERE Id = '$produktEf';
UPDATE Products SET EngravingAllowed = 0 WHERE Id = '$produktEvtin';
"@ | Out-Null

function VarniGraviraneto {
    & sqlcmd -S localhost -d PeroDb -E -I -Q @"
UPDATE Products SET EngravingAllowed = $graviranePredi WHERE Id = '$produktEf';
UPDATE Products SET EngravingAllowed = $graviranePrediEvtin WHERE Id = '$produktEvtin';
"@ | Out-Null
}

# --- Pomoshtnici za kolichkata -------------------------------------------

function Kolichka($sesiya, [string]$token = $null) {
    $o = Zayavka ($api + '/api/cart') 'GET' $null $token $sesiya

    return @{ Kod = $o.Kod; Danni = (Obekt $o.Telo) }
}

function Dobavi($sesiya, [string]$variant, [int]$broy = 1, $gravirane = $null, [string]$token = $null) {
    $telo = @{ productVariantId = $variant; quantity = $broy }
    if ($null -ne $gravirane) { $telo['engravingText'] = $gravirane }

    $o = Zayavka ($api + '/api/cart/items') 'POST' (Json $telo) $token $sesiya

    return @{ Kod = $o.Kod; Danni = (Obekt $o.Telo); Telo = $o.Telo }
}

function Redove($kolichka) {
    if ($null -eq $kolichka -or $null -eq $kolichka.items) { return , @() }

    # Pak vodeshta zapetaya: inache zasada 8 udarya vtori pat, na izlizane ot
    # TAZI funkciya.
    return , (KatoSpisak $kolichka.items)
}

# ========================================================================
# 1-6. Kolichkata na GOST
# ========================================================================

$gost = NovaSesiya
$prazna = Kolichka $gost

Otchet '1. Prazna kolichka se chete bez vhod' `
    ($prazna.Kod -eq 200 -and $prazna.Danni -and $prazna.Danni.itemCount -eq 0) `
    ('kod: ' + $prazna.Kod)

Otchet '2. Chetene bez biskvitka NE sazdava zapis v bazata' `
    ((BroyKolichki 'UserId IS NULL') -eq 0) `
    ('kolichki: ' + (BroyKolichki 'UserId IS NULL'))

$dobaveno = Dobavi $gost $variantEf 2

Otchet '3. Dobavyaneto varshta celiya izgled s broyacha' `
    ($dobaveno.Kod -eq 200 -and $dobaveno.Danni.itemCount -eq 2 -and $dobaveno.Danni.lineCount -eq 1) `
    ('kod: ' + $dobaveno.Kod + ' broy: ' + $dobaveno.Danni.itemCount)

Otchet '4. Dobavyaneto sazdava kolichka na gost v bazata' `
    ((BroyKolichki 'UserId IS NULL') -eq 1)

$ponovo = Kolichka $gost

Otchet '5. Kolichkata ozhivyava pri vtora zayavka (biskvitkata nosi klyucha)' `
    ($ponovo.Danni.itemCount -eq 2 -and (Redove $ponovo.Danni).Count -eq 1)

$drugBrauzar = NovaSesiya
$chuzhda = Kolichka $drugBrauzar

Otchet '6. Drug brauzar NE vizhda chuzhdata kolichka' `
    ((Redove $chuzhda.Danni).Count -eq 0)

# ========================================================================
# 7-13. Samolichnostta na reda (R98) i graviraneto
# ========================================================================

$sabrano = Dobavi $gost $variantEf 1

Otchet '7. Sashtiyat variant bez gravirane sabira kolichestvata' `
    ((Redove $sabrano.Danni).Count -eq 1 -and $sabrano.Danni.itemCount -eq 3)

$grav1 = Dobavi $gost $variantEf 1 $ZA_MARIYA
$grav2 = Dobavi $gost $variantEf 1 $ZA_IVAN
$sledGravirane = Redove $grav2.Danni

Otchet '8. Dva razlichni teksta za gravirane sa DVA reda' `
    ($grav2.Danni.lineCount -eq 3) `
    ('redove: ' + $grav2.Danni.lineCount)

$sMariya = $sledGravirane | Where-Object { $_.engravingText -eq $ZA_MARIYA }
$sIvan = $sledGravirane | Where-Object { $_.engravingText -eq $ZA_IVAN }

Otchet '9. Dvata reda nosyat razlichniya si tekst' `
    ($null -ne $sMariya -and $null -ne $sIvan)

$sashtiyat = Dobavi $gost $variantEf 1 ('  ' + $ZA_MARIYA + '  ')
$sledInterval = (Redove $sashtiyat.Danni) | Where-Object { $_.engravingText -eq $ZA_MARIYA }

Otchet '10. Sashtiyat tekst s izlishni intervali e SASHTIYAT red' `
    ($sashtiyat.Danni.lineCount -eq 3 -and $sledInterval.quantity -eq 2) `
    ('redove: ' + $sashtiyat.Danni.lineCount)

Otchet '11. Graviraneto vliza v cenata na broyka' `
    ($null -ne $sMariya -and $sMariya.engravingPrice -and $sMariya.unitPrice -gt $cenaEf) `
    ('edinichna: ' + $sMariya.unitPrice + ' cena: ' + $cenaEf)

$bezGravirane = Dobavi $gost $variantEvtin 1 $ZA_MARIYA

Otchet '12. Tekst pri produkt bez gravirane se otkazva' `
    ($bezGravirane.Kod -eq 400 -and (Kod $bezGravirane.Telo) -eq 'cart.engraving_not_allowed') `
    ('kod: ' + $bezGravirane.Kod + ' ' + (Kod $bezGravirane.Telo))

$dalagTekst = Dobavi $gost $variantEf 1 ('a' * 300)

Otchet '13. Tekst nad limita se otkazva' `
    ($dalagTekst.Kod -eq 400 -and (Kod $dalagTekst.Telo) -eq 'cart.engraving_too_long') `
    ('kod: ' + $dalagTekst.Kod + ' ' + (Kod $dalagTekst.Telo))

# ========================================================================
# 14-20. Kolichestvo, nalichnost, limiti
# ========================================================================

$redZaSmyana = (Redove $sashtiyat.Danni) | Where-Object { $null -eq $_.engravingText } | Select-Object -First 1

$smyana = Zayavka ($api + '/api/cart/items/' + $redZaSmyana.id) 'PUT' (Json @{ quantity = 5 }) $null $gost
$sledSmyana = Obekt $smyana.Telo
$prenesen = (Redove $sledSmyana) | Where-Object { $_.id -eq $redZaSmyana.id }

Otchet '14. Kolichestvoto se smenya i sumata se preizchislyava' `
    ($smyana.Kod -eq 200 -and $prenesen.quantity -eq 5 -and $prenesen.lineTotal -eq ($prenesen.unitPrice * 5)) `
    ('kod: ' + $smyana.Kod)

$nula = Zayavka ($api + '/api/cart/items/' + $redZaSmyana.id) 'PUT' (Json @{ quantity = 0 }) $null $gost

Otchet '15. Nula kato kolichestvo se otkazva (premahvaneto e otdelno deystvie)' `
    ($nula.Kod -eq 400 -and (Kod $nula.Telo) -eq 'cart.quantity_out_of_range') `
    ('kod: ' + $nula.Kod + ' ' + (Kod $nula.Telo))

$nadTavana = Dobavi $gost $variantEf 100

Otchet '16. Kolichestvo nad tavana se otkazva' `
    ($nadTavana.Kod -eq 400 -and (Kod $nadTavana.Telo) -eq 'cart.quantity_out_of_range') `
    ('kod: ' + $nadTavana.Kod + ' ' + (Kod $nadTavana.Telo))

if ($variantIzcherpan) {
    $izcherpan = Dobavi $gost $variantIzcherpan 1

    Otchet '17. Izcherpan variant NE se dobavya' `
        ($izcherpan.Kod -eq 400 -and (Kod $izcherpan.Telo) -eq 'cart.out_of_stock') `
        ('kod: ' + $izcherpan.Kod + ' ' + (Kod $izcherpan.Telo))
}
else {
    Otchet '17. Izcherpan variant NE se dobavya' $false 'nyama izcherpan variant v bazata'
}

# Svalen produkt: ako v bazata nyama takav, skriptat SVALYA treti produkt za
# edna zayavka i go varshta. Da se propusne proverkata, zashtoto seed-at nyama
# svalen produkt, bi znachilo kriteriy, koyto nikoga ne se meri.
$variantZaSvalyane = $variantSvalen
$produktZaVarshtane = ''

if (-not $variantZaSvalyane) {
    $variantZaSvalyane = Edno @"
SELECT TOP 1 CAST(v.Id AS NVARCHAR(50))
FROM ProductVariants v
JOIN Products p ON p.Id = v.ProductId
WHERE p.Status = 'Published' AND v.Id <> '$variantEf' AND v.Id <> '$variantEvtin'
"@

    if ($variantZaSvalyane) {
        $produktZaVarshtane = Edno "SELECT CAST(ProductId AS NVARCHAR(50)) FROM ProductVariants WHERE Id = '$variantZaSvalyane'"

        & sqlcmd -S localhost -d PeroDb -E -I `
            -Q "UPDATE Products SET Status = 'Hidden' WHERE Id = '$produktZaVarshtane';" | Out-Null
    }
}

if ($variantZaSvalyane) {
    $svalen = Dobavi $gost $variantZaSvalyane 1

    Otchet '18. Svalen ot prodazhba produkt NE se dobavya (404)' `
        ($svalen.Kod -eq 404 -and (Kod $svalen.Telo) -eq 'cart.variant_not_found') `
        ('kod: ' + $svalen.Kod + ' ' + (Kod $svalen.Telo))
}
else {
    Otchet '18. Svalen ot prodazhba produkt NE se dobavya (404)' $false 'nyama treti produkt v bazata'
}

if ($produktZaVarshtane) {
    & sqlcmd -S localhost -d PeroDb -E -I `
        -Q "UPDATE Products SET Status = 'Published' WHERE Id = '$produktZaVarshtane';" | Out-Null
}

# Nalichnostta pada SLED dobavyaneto: kolichkata ne popravya malchelivo.
$sesiyaNalichnost = NovaSesiya
$predNalichnost = Dobavi $sesiyaNalichnost $variantEf 3
$nalichnostPredi = [int](Edno "SELECT CAST(Stock AS NVARCHAR(20)) FROM ProductVariants WHERE Id = '$variantEf'")

& sqlcmd -S localhost -d PeroDb -E -I -Q "UPDATE ProductVariants SET Stock = 1 WHERE Id = '$variantEf';" | Out-Null

$sledSpad = Kolichka $sesiyaNalichnost
$redatSledSpad = (Redove $sledSpad.Danni) | Select-Object -First 1

Otchet '19. Spadnala nalichnost dava preduprezhdenie, a ne malchi' `
    ($redatSledSpad.warning -eq 'NedostatachnaNalichnost' -and $redatSledSpad.quantity -eq 3) `
    ('preduprezhdenie: ' + $redatSledSpad.warning)

Otchet '20. Redat nosi istinskata nalichnost, za teksta na preduprezhdenieto' `
    ($redatSledSpad.stock -eq 1) `
    ('nalichnost: ' + $redatSledSpad.stock)

& sqlcmd -S localhost -d PeroDb -E -I -Q "UPDATE ProductVariants SET Stock = $nalichnostPredi WHERE Id = '$variantEf';" | Out-Null

# ========================================================================
# 21-24. Cenata (R96)
# ========================================================================

$sesiyaCena = NovaSesiya
$predCena = Dobavi $sesiyaCena $variantEf 1
$redPredCena = (Redove $predCena.Danni) | Select-Object -First 1
$novaCena = $cenaEf + 20

& sqlcmd -S localhost -d PeroDb -E -I -Q "UPDATE ProductVariants SET Price = $($novaCena.ToString([Globalization.CultureInfo]::InvariantCulture)), SalePrice = NULL WHERE Id = '$variantEf';" | Out-Null

$sledCena = Kolichka $sesiyaCena
$redSledCena = (Redove $sledCena.Danni) | Select-Object -First 1

Otchet '21. Promenena cena se saobshtava' `
    ($redSledCena.warning -eq 'PromenenaCena') `
    ('preduprezhdenie: ' + $redSledCena.warning)

Otchet '22. Redat pomni cenata pri dobavyane, SAMO za saobshtenieto' `
    ($redSledCena.priceAtAdd -eq $redPredCena.unitPrice) `
    ('priceAtAdd: ' + $redSledCena.priceAtAdd)

Otchet '23. Edinichnata cena e NOVATA, ne zamrazenata' `
    ($redSledCena.unitPrice -eq $novaCena) `
    ('edinichna: ' + $redSledCena.unitPrice + ' ochakvana: ' + $novaCena)

Otchet '24. Sumata polzva novata cena' `
    ($sledCena.Danni.subtotal -eq $novaCena) `
    ('suma: ' + $sledCena.Danni.subtotal)

& sqlcmd -S localhost -d PeroDb -E -I -Q "UPDATE ProductVariants SET Price = $($cenaEf.ToString([Globalization.CultureInfo]::InvariantCulture)) WHERE Id = '$variantEf';" | Out-Null

# ========================================================================
# 25-29. Nedostapniyat red (R104)
# ========================================================================

$sesiyaSkrit = NovaSesiya
$predSkrivane = Dobavi $sesiyaSkrit $variantEf 1
$predSkrivane = Dobavi $sesiyaSkrit $variantEvtin 1
$cenaNaEvtiniya = ((Redove $predSkrivane.Danni) | Where-Object { $_.productVariantId -eq $variantEvtin }).unitPrice

& sqlcmd -S localhost -d PeroDb -E -I -Q "UPDATE Products SET Status = 'Hidden' WHERE Id = '$produktEf';" | Out-Null

$sledSkrivane = Kolichka $sesiyaSkrit
$skritiyat = (Redove $sledSkrivane.Danni) | Where-Object { $_.productVariantId -eq $variantEf }

Otchet '25. Skrit produkt ostavya VIDIM red v kolichkata' `
    ($null -ne $skritiyat) `
    ('redove: ' + (Redove $sledSkrivane.Danni).Count)

Otchet '26. Redat e otbelyazan kato nedostapen' `
    ($skritiyat.available -eq $false -and $skritiyat.warning -eq 'Nedostapen') `
    ('available: ' + $skritiyat.available + ' ' + $skritiyat.warning)

Otchet '27. Nedostapniyat red e IZVAN sumata' `
    ($skritiyat.lineTotal -eq 0 -and $sledSkrivane.Danni.subtotal -eq $cenaNaEvtiniya) `
    ('suma: ' + $sledSkrivane.Danni.subtotal + ' ochakvana: ' + $cenaNaEvtiniya)

Otchet '28. Kolichkata kazva, che ima nedostapen red' `
    ($sledSkrivane.Danni.hasUnavailable -eq $true)

Otchet '29. Broyachat na artikulite broi i nedostapnite (redat se vizhda)' `
    ($sledSkrivane.Danni.itemCount -eq 2) `
    ('broy: ' + $sledSkrivane.Danni.itemCount)

& sqlcmd -S localhost -d PeroDb -E -I -Q "UPDATE Products SET Status = 'Published' WHERE Id = '$produktEf';" | Out-Null

# ========================================================================
# 30-33. Premahvane, izprazvane, chuzhd red
# ========================================================================

$sesiyaMahane = NovaSesiya
$predMahane = Dobavi $sesiyaMahane $variantEf 1
$redZaMahane = (Redove $predMahane.Danni) | Select-Object -First 1

$mahnat = Zayavka ($api + '/api/cart/items/' + $redZaMahane.id) 'DELETE' $null $null $sesiyaMahane

Otchet '30. Redat se premahva' `
    ($mahnat.Kod -eq 200 -and (Redove (Obekt $mahnat.Telo)).Count -eq 0) `
    ('kod: ' + $mahnat.Kod)

Dobavi $sesiyaMahane $variantEf 1 | Out-Null
Dobavi $sesiyaMahane $variantEvtin 1 | Out-Null

$izprazneno = Zayavka ($api + '/api/cart') 'DELETE' $null $null $sesiyaMahane

Otchet '31. Kolichkata se izprazva' `
    ($izprazneno.Kod -eq 200 -and (Redove (Obekt $izprazneno.Telo)).Count -eq 0) `
    ('kod: ' + $izprazneno.Kod)

$sesiyaChuzhda = NovaSesiya
$chuzhdoDobavyane = Dobavi $sesiyaChuzhda $variantEf 1
$chuzhdRed = (Redove $chuzhdoDobavyane.Danni) | Select-Object -First 1

$sesiyaKradec = NovaSesiya
Dobavi $sesiyaKradec $variantEf 1 | Out-Null

$opit = Zayavka ($api + '/api/cart/items/' + $chuzhdRed.id) 'DELETE' $null $null $sesiyaKradec

Otchet '32. Chuzhd red varshta 404, ne 403 (404 ne potvarzhdava, che sashtestvuva)' `
    ($opit.Kod -eq 404 -and (Kod $opit.Telo) -eq 'cart.item_not_found') `
    ('kod: ' + $opit.Kod + ' ' + (Kod $opit.Telo))

$sledOpita = Kolichka $sesiyaChuzhda

Otchet '33. Chuzhdata kolichka e nedokosnata' `
    ((Redove $sledOpita.Danni).Count -eq 1)

# ========================================================================
# 34-39. Slivaneto pri vhod (R95)
# ========================================================================

function NovImeyl([string]$belezhka) {
    return $PREFIKS + '-' + $belezhka + '-' + [Guid]::NewGuid().ToString('N').Substring(0, 8) + '@pero.bg'
}

$imeylNaKlienta = NovImeyl 'klient'
$sesiyaVhod = NovaSesiya

$registraciya = Zayavka ($api + '/api/auth/register') 'POST' (Json @{
    email     = $imeylNaKlienta
    password  = $KLIENTSKA_PAROLA
    firstName = $IME
    lastName  = $FAMILIYA
}) $null $sesiyaVhod

$klientToken = [string](Obekt $registraciya.Telo).accessToken

Otchet '34. Registraciyata stana (bez neya ostalnoto nyama smisal)' `
    ($registraciya.Kod -eq 200 -and $klientToken)

if (-not $klientToken) {
    Write-Host 'Bez klientski profil slivaneto ne mozhe da se proveri.' -ForegroundColor Red
    Pochisti
    Get-Process -Name Pero.Api -ErrorAction SilentlyContinue | Stop-Process -Force
    exit 1
}

# Profilna kolichka: edin red s gravirane.
Dobavi $sesiyaVhod $variantEf 1 $ZA_MARIYA $klientToken | Out-Null

# Drug brauzar, sashtiyat chovek: slaga kato GOST i vliza.
$sesiyaGost = NovaSesiya
Dobavi $sesiyaGost $variantEf 2 $ZA_MARIYA | Out-Null
Dobavi $sesiyaGost $variantEf 1 $ZA_IVAN | Out-Null
Dobavi $sesiyaGost $variantEvtin 1 | Out-Null

$gostKolichkiPredi = BroyKolichki 'UserId IS NULL'

$vhod = Zayavka ($api + '/api/auth/login') 'POST' (Json @{
    email    = $imeylNaKlienta
    password = $KLIENTSKA_PAROLA
}) $null $sesiyaGost

$tokenSledVhod = [string](Obekt $vhod.Telo).accessToken

Otchet '35. Vhodat stana' ($vhod.Kod -eq 200 -and $tokenSledVhod)

$sledSlivane = Kolichka $sesiyaGost $tokenSledVhod
$redoveSledSlivane = Redove $sledSlivane.Danni
$sliyanMariya = $redoveSledSlivane | Where-Object { $_.engravingText -eq $ZA_MARIYA }
$sliyanIvan = $redoveSledSlivane | Where-Object { $_.engravingText -eq $ZA_IVAN }

Otchet '36. Slivaneto SABIRA kolichestvata po variant i gravirane' `
    ($sliyanMariya.quantity -eq 3) `
    ('kolichestvo: ' + $sliyanMariya.quantity)

Otchet '37. Redovete, koito gi nyama v profilnata, se DOBAVYAT' `
    ($null -ne $sliyanIvan -and $redoveSledSlivane.Count -eq 3) `
    ('redove: ' + $redoveSledSlivane.Count)

Otchet '38. Gost-kolichkata izchezva sled slivaneto' `
    ((BroyKolichki 'UserId IS NULL') -eq ($gostKolichkiPredi - 1)) `
    ('predi: ' + $gostKolichkiPredi + ' sega: ' + (BroyKolichki 'UserId IS NULL'))

Otchet '39. Klientat ima tochno EDNA profilna kolichka' `
    ((BroyKolichki "UserId IN (SELECT Id FROM Users WHERE Email = '$imeylNaKlienta')") -eq 1)

# Vlyazal chovek s biskvitka ot star kluch vizhda PROFILNATA si kolichka.
$sesiyaStarKlyuch = NovaSesiya
Dobavi $sesiyaStarKlyuch $variantEvtin 1 | Out-Null
$sStariya = Kolichka $sesiyaStarKlyuch $tokenSledVhod

Otchet '40. Vlyazal s biskvitka ot star kluch vizhda PROFILNATA si kolichka' `
    ((Redove $sStariya.Danni).Count -eq 3) `
    ('redove: ' + (Redove $sStariya.Danni).Count)

# ========================================================================
# 41-46. Pragat za bezplatna dostavka (R101)
# ========================================================================

$nastroyki = Zayavka ($api + '/api/shop/settings') 'GET' $null $adminToken
$pragat = [decimal](Obekt $nastroyki.Telo).freeShippingThreshold

Otchet '41. Pragat se chete ot nastroykite' `
    ($nastroyki.Kod -eq 200 -and $pragat -gt 0) `
    ('prag: ' + $pragat)

$sesiyaPrag = NovaSesiya
$malko = Dobavi $sesiyaPrag $variantEvtin 1
$lentaMalko = $malko.Danni.freeShipping

Otchet '42. Pod praga lentata pokazva ostatak i chasten dyal' `
    ($lentaMalko.show -eq $true -and $lentaMalko.reached -eq $false -and
        $lentaMalko.remaining -eq ($pragat - $malko.Danni.subtotal) -and
        $lentaMalko.progress -lt 1) `
    ('ostatak: ' + $lentaMalko.remaining + ' dyal: ' + $lentaMalko.progress)

$mnogo = Dobavi $sesiyaPrag $variantEf 2
$lentaMnogo = $mnogo.Danni.freeShipping

Otchet '43. Nad praga lentata e palna i ostatakat e nula' `
    ($lentaMnogo.reached -eq $true -and $lentaMnogo.remaining -eq 0 -and $lentaMnogo.progress -eq 1) `
    ('dostignat: ' + $lentaMnogo.reached)

$otricatelen = Zayavka ($api + '/api/shop/settings') 'PUT' (Json @{ freeShippingThreshold = -5 }) $adminToken

Otchet '44. Otricatelen prag se otkazva' `
    ($otricatelen.Kod -eq 400 -and (Kod $otricatelen.Telo) -eq 'shop.threshold_negative') `
    ('kod: ' + $otricatelen.Kod + ' ' + (Kod $otricatelen.Telo))

$visok = Zayavka ($api + '/api/shop/settings') 'PUT' (Json @{ freeShippingThreshold = 999999 }) $adminToken

Otchet '45. Nepravdopodobno visok prag se otkazva' `
    ($visok.Kod -eq 400 -and (Kod $visok.Telo) -eq 'shop.threshold_too_high') `
    ('kod: ' + $visok.Kod + ' ' + (Kod $visok.Telo))

Zayavka ($api + '/api/shop/settings') 'PUT' (Json @{ freeShippingThreshold = 0 }) $adminToken | Out-Null

$sNulevPrag = Kolichka $sesiyaPrag

Otchet '46. Prag nula izklyuchva lentata (a ne pravi vsichko bezplatno)' `
    ($sNulevPrag.Danni.freeShipping.show -eq $false) `
    ('show: ' + $sNulevPrag.Danni.freeShipping.show)

Zayavka ($api + '/api/shop/settings') 'PUT' (Json @{ freeShippingThreshold = $pragat }) $adminToken | Out-Null

# Nastroykite sa SAMO za administrator.
$bezPrava = Zayavka ($api + '/api/shop/settings') 'GET' $null $klientToken

Otchet '47. Klientskiyat token NE otvarya nastroykite na magazina' `
    ($bezPrava.Kod -eq 403 -or $bezPrava.Kod -eq 401) `
    ('kod: ' + $bezPrava.Kod)

# ========================================================================
# 48-51. Sarvarnata ramka i SEO
# ========================================================================

$stranicaKolichka = Zayavka ($api + '/kolichka') 'GET' $null $null $null 'text/html'

Otchet '48. `/kolichka` se rendira ot sarvara' `
    ($stranicaKolichka.Kod -eq 200) `
    ('kod: ' + $stranicaKolichka.Kod)

Otchet '49. `/kolichka` nosi noindex, nofollow' `
    ($stranicaKolichka.Telo -match 'noindex' -and $stranicaKolichka.Telo -match 'nofollow')

$stranicaPorachka = Zayavka ($api + '/poracha') 'GET' $null $null $null 'text/html'

Otchet '50. `/poracha` sashtestvuva (butonat v kolichkata vodi nyakade)' `
    ($stranicaPorachka.Kod -eq 200 -and $stranicaPorachka.Telo -match 'noindex') `
    ('kod: ' + $stranicaPorachka.Kod)

$karta = Zayavka ($api + '/sitemap.xml') 'GET' $null $null $null 'application/xml'

Otchet '51. Kolichkata ya NYAMA v kartata na sayta' `
    ($karta.Kod -eq 200 -and $karta.Telo -notmatch '/kolichka' -and $karta.Telo -notmatch '/poracha')

# ========================================================================
# 52-56. Proverki po fayl - reshenia, koito zhiveyat v koda
# ========================================================================

$konfiguraciya = Tekst 'backend/src/Pero.Infrastructure/Persistence/Configurations/CartItemConfiguration.cs'

Otchet '52. Unikalniyat indeks e BEZ filtar (inache negraviraniyat red ne e pazen)' `
    ($konfiguraciya -match 'HasFilter\(null\)')

$zadacha = Tekst 'backend/src/Pero.Infrastructure/Jobs/CleanUpExpiredCartsJob.cs'

Otchet '53. Pochistvaneto pipa SAMO gost-kolichki' `
    ($zadacha -match 'UserId == null')

$kontroler = Tekst 'backend/src/Pero.Api/Controllers/CartController.cs'

Otchet '54. Biskvitkata na kolichkata e HttpOnly i SameSite=Lax' `
    ($kontroler -match 'HttpOnly = true' -and $kontroler -match 'SameSiteMode\.Lax')

$usluga = Tekst 'backend/src/Pero.Application/Carts/CartService.cs'

Otchet '55. Cenata se chete NANOVO pri vsyako chetene (R96)' `
    ($usluga -match 'VariantPrice\.Tekushta')

$lenta = Tekst 'frontend/storefront/src/components/kolichka/LentaDostavka.tsx'
$kolichkaStranica = Tekst 'frontend/storefront/src/pages/KolichkaPage.tsx'
$minikolichka = Tekst 'frontend/storefront/src/components/header/KolichkaButon.tsx'
$zonaDeystvie = Tekst 'frontend/storefront/src/components/produkt/ZonaNaDeystvieto.tsx'

Otchet '56. Lentata za dostavka e EDIN komponent za trite mesta' `
    ($lenta -ne '' -and $kolichkaStranica -match 'LentaDostavka' -and
        $minikolichka -match 'LentaDostavka' -and $zonaDeystvie -match 'LentaDostavka')

Otchet '57. Mini kolichkata NE pravi svoya zayavka (R102)' `
    ($minikolichka -match 'useKolichkata' -and $minikolichka -notmatch 'vzemiKolichkata')

Otchet '58. Potvarzhdenieto sled dobavyane ima TRI izhoda' `
    ($zonaDeystvie -match '/kolichka' -and $zonaDeystvie -match '/poracha' -and
        $zonaDeystvie -match 'dobaveno__prodalzhi')

# ========================================================================
# Pochistvane i otchet
# ========================================================================

Write-Host ''
Write-Host 'Pochistvane sled puska...' -ForegroundColor DarkGray
Pochisti
VarniGraviraneto

Write-Host ''

if ($script:uspeh -eq $script:obshto) {
    Write-Host ('Rezultat: ' + $script:uspeh + ' ot ' + $script:obshto) -ForegroundColor Green
}
else {
    Write-Host ('Rezultat: ' + $script:uspeh + ' ot ' + $script:obshto) -ForegroundColor Red
}

Get-Process -Name Pero.Api -ErrorAction SilentlyContinue | Stop-Process -Force
Write-Host 'API-to e spryano zaradi bilda. Pusni .\tools\start.ps1, ako shte probvash v brauzara.' -ForegroundColor DarkGray

if ($script:uspeh -ne $script:obshto) { exit 1 }
