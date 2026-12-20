# Proverka na Etap 11 - dostavka, plashtane, DDS, srok kato data.
#
#   .\tools\proverka-etap-11.ps1
#
# Skriptat iska parolata na testovite profili: vliza kato administrator, za
# da pipne metodite na dostavka i targovskite nastroyki, i kato upravitel, za
# da provery che TOY ne gi pipa.
#   .\tools\proverka-etap-11.ps1 -Parola '...'
#
# Vsichko, koeto sazdava, nosi `p11` v koda ili v imeyla, i se trie i PREDI,
# i SLED puska. Targovskite nastroyki se VRASHTAT kakvito sa bili: skript,
# koyto ostavya DDS na devet procenta, e po-losh ot lipsvasht skript.
#
# Kray na proverkite po HTTP skriptat SPIRA Pero.Api: inache bildat pada s
# MSB3027, zashtoto varvyashtiyat process darzhi DLL-ite.
#
# Skriptat e CHISTA LATINICA. PowerShell 5.1 chete `.ps1` sas sistemnata
# kodova stranica, a ne UTF-8: kirilitsa, napisana direktno tuk, stiga do
# API-to razvalena. Zatova kirilskite dumi se sglobyavat ot kodove (`Duma`).
#
# ZASADA 9 (namerena v tozi etap, no ne v tozi fayl): `-replace` v PowerShell
# e NECHUVSTVITELEN kam regista po podrazbirane. Zamyana na 'raboTen' s
# 'raboten' prevarna i `ERabotenDen` v `ErabotenDen`. Za tochna zamyana -
# `-creplace`.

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

# ZASADA 8 (Etap 10): `return` RAZGAZHDA masiv s edin element i `.Count`
# izliza PRAZNO, ne 1. Vodeshtata zapetaya na VSYAKO nivo pravi masiv ot
# masiva; konveyerat vadi edno nivo i ostava originalniyat masiv.
function KatoSpisak($stoynost) {
    if ($null -eq $stoynost) { return , @() }
    return , [object[]]$stoynost
}

Write-Host ''
Write-Host 'Etap 11 - dostavka i plashtane: data, prag, DDS, savmestimost' -ForegroundColor Cyan
Write-Host ''

$parola = $Parola

if (-not $parola) {
    $taen = Read-Host 'Parola na testovite profili' -AsSecureString
    $ukazatel = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($taen)
    $parola = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($ukazatel)
    [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($ukazatel)
}

if ([string]::IsNullOrWhiteSpace($parola)) {
    Write-Host 'Bez parola proverkite za nastroykite i pravata nyamat smisal.' -ForegroundColor Red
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

$upravitelToken = Token 'upravitel@pero.bg' $parola

$PREFIKS = 'p11'

# Gradat e CHISTA LATINICA nalozhitelno: redat se vmakva prez `sqlcmd -Q`, a
# toy chete komandniya red sas sistemnata kodova stranica. Kirilsko ime na
# grad, podadeno tam, vliza v bazata razvaleno i tarseneto posle ne go
# namira - greshka, koyato izglezhda kato greshka v tarseneto.
$GRAD = 'Gradishte p11'
$ZA_MARIYA = Duma @(0x0417, 0x0430, 0x0020, 0x041C, 0x0430, 0x0440, 0x0438, 0x044F)

# --- Pochistvane --------------------------------------------------------

function Pochisti {
    $zayavka = @(
        "DELETE FROM ShippingMethods WHERE Code LIKE '$PREFIKS-%';",
        "DELETE FROM PaymentMethods WHERE Code LIKE '$PREFIKS-%';",
        "DELETE FROM CourierOffices WHERE ExternalId LIKE '$PREFIKS-%';",
        "DELETE FROM CartItems WHERE CartId IN (SELECT Id FROM Carts WHERE UserId IS NULL);",
        "DELETE FROM Carts WHERE UserId IS NULL;"
    ) -join ' '

    & sqlcmd -S localhost -d PeroDb -E -I -Q $zayavka | Out-Null
}

function Edno([string]$zayavka) {
    $red = & sqlcmd -S localhost -d PeroDb -E -I -h -1 -W -Q ("SET NOCOUNT ON; " + $zayavka)

    return ($red | Where-Object { $_ -and $_.Trim() -ne '' } | Select-Object -First 1)
}

Write-Host 'Pochistvane sled predishen pusk...' -ForegroundColor DarkGray
Pochisti

# Targovskite nastroyki se zapomnyat, za da se varnat nakraya.
$nastroykiPredi = Obekt (Zayavka ($api + '/api/shop/settings') 'GET' $null $adminToken).Telo

if ($null -eq $nastroykiPredi) {
    Write-Host 'Nastroykite na magazina ne se prochetoha.' -ForegroundColor Red
    exit 1
}

function VarniNastroykite {
    if ($null -eq $nastroykiPredi) { return }

    [void](Zayavka ($api + '/api/shop/settings') 'PUT' (Json @{
                freeShippingThreshold = $nastroykiPredi.freeShippingThreshold
                vatRate               = $nastroykiPredi.vatRate
                cutOffHour            = $nastroykiPredi.cutOffHour
                bankName              = $nastroykiPredi.bankName
                bankIban              = $nastroykiPredi.bankIban
                bankBic               = $nastroykiPredi.bankBic
                bankHolder            = $nastroykiPredi.bankHolder
            }) $adminToken)
}

# Produkt za kolichkata: skriptat NE sazdava produkti, vzima gi ot bazata.
# `Status` se pazi kato NIZ, ne kato chislo.
$variant = Edno @"
SELECT TOP 1 CAST(v.Id AS NVARCHAR(50))
FROM ProductVariants v
JOIN Products p ON p.Id = v.ProductId
WHERE p.Status = 'Published' AND v.IsActive = 1 AND v.Stock >= 3
ORDER BY v.Price DESC
"@

if (-not $variant) {
    Write-Host 'Nyama nalichen variant v bazata.' -ForegroundColor Red
    VarniNastroykite
    exit 1
}

# Nito edin produkt v seed-a ne pozvolyava gravirane: vavezhdaneto mu e rabota
# na targoveca, ne na seed-a. Skriptat go VKLYUCHVA za edin produkt i go
# varshta v kraya - sashto kakto pravi s praga i so stavkata. Predmetat tuk e
# srokat, ne vavezhdaneto.
#
# Parviyat pusk padna tochno na tazi proverka: skriptat tarseshe produkt s
# `EngravingExtraDays > 0` i ne namirashe NITO EDIN.
$produktNaVarianta = Edno "SELECT CAST(ProductId AS NVARCHAR(50)) FROM ProductVariants WHERE Id = '$variant'"

$graviranePredi = Edno "SELECT CAST(EngravingAllowed AS NVARCHAR(5)) FROM Products WHERE Id = '$produktNaVarianta'"
$dniPredi = Edno "SELECT CAST(EngravingExtraDays AS NVARCHAR(10)) FROM Products WHERE Id = '$produktNaVarianta'"

& sqlcmd -S localhost -d PeroDb -E -I -Q @"
UPDATE Products SET EngravingAllowed = 1, EngravingMaxChars = 26, EngravingPrice = 12.00, EngravingExtraDays = 2 WHERE Id = '$produktNaVarianta';
"@ | Out-Null

function VarniGraviraneto {
    & sqlcmd -S localhost -d PeroDb -E -I -Q @"
UPDATE Products SET EngravingAllowed = $graviranePredi, EngravingExtraDays = $dniPredi WHERE Id = '$produktNaVarianta';
"@ | Out-Null
}

# ========================================================================
# 1-8. Kraynata tochka za opciite
# ========================================================================

$gost = NovaSesiya
$opciiOtg = Zayavka ($api + '/api/checkout/options') 'GET' $null $null $gost
$opcii = Obekt $opciiOtg.Telo

Otchet '1. /api/checkout/options otgovarya na gost bez kolichka' `
    ($opciiOtg.Kod -eq 200 -and $null -ne $opcii) ('kod ' + $opciiOtg.Kod)

$metodi = KatoSpisak $opcii.shipping
$plashtaniya = KatoSpisak $opcii.payment

Otchet '2. Ima poneto tri metoda na dostavka i tri nachina na plashtane' `
    ($metodi.Count -ge 3 -and $plashtaniya.Count -ge 3) `
    ('dostavka ' + $metodi.Count + ', plashtane ' + $plashtaniya.Count)

$vsichkiSData = $true
$vsichkiVRabotenDen = $true

foreach ($m in $metodi) {
    if ($m.deliveryFrom -notmatch '^\d{4}-\d{2}-\d{2}$') { $vsichkiSData = $false }
    if ($m.deliveryTo -notmatch '^\d{4}-\d{2}-\d{2}$') { $vsichkiSData = $false }

    foreach ($d in @($m.deliveryFrom, $m.deliveryTo)) {
        if ($d -match '^\d{4}-\d{2}-\d{2}$') {
            $den = ([datetime]::ParseExact($d, 'yyyy-MM-dd', $null)).DayOfWeek

            if ($den -eq 'Saturday' -or $den -eq 'Sunday') { $vsichkiVRabotenDen = $false }
        }
    }
}

# R108: srokat e KONKRETNA DATA, ne "1-2 raboten den". Tova e razlikata
# mezhdu srok, koyto klientat mozhe da provery, i obeshtanie na edro.
Otchet '3. Vseki metod nosi konkretna DATA, ne broy dni' $vsichkiSData

Otchet '4. Nito edna data ne pada v sabota ili nedelya' $vsichkiVRabotenDen

$obratenProzorec = $false

foreach ($m in $metodi) {
    if ([string]::Compare([string]$m.deliveryFrom, [string]$m.deliveryTo) -gt 0) {
        $obratenProzorec = $true
    }
}

Otchet '5. Prozorecat ne e naopaki (nachaloto ne e sled kraya)' (-not $obratenProzorec)

$svedeniyaZaDDS = $opcii.vat

Otchet '6. Razbivkata na DDS e v tyaloto i stavkata e drob pod edinica' `
    ($null -ne $svedeniyaZaDDS -and $svedeniyaZaDDS.rate -gt 0 -and $svedeniyaZaDDS.rate -lt 1) `
    ('stavka ' + $svedeniyaZaDDS.rate)

$sPrichina = $true

foreach ($p in $plashtaniya) {
    $nesavmestimi = KatoSpisak $p.incompatibleWith

    if ($nesavmestimi.Count -gt 0 -and [string]::IsNullOrWhiteSpace([string]$p.reason)) {
        $sPrichina = $false
    }
}

# "Ne e nalichen" bez obyasnenie kara klienta da smenya metoda naposoki.
Otchet '7. Nesavmestimiyat nachin nosi PRICHINA, ne samo otkaz' $sPrichina

$biskvitkiNaOpciite = KatoSpisak (
    $gost.Cookies.GetCookies([Uri]$api) | Where-Object { $_.Name -eq 'pero_cart' })

Otchet '8. Chetene na opciite NE razhda kolichka (produktovata stranica gi vika)' `
    ($null -eq $biskvitkiNaOpciite -or $biskvitkiNaOpciite.Count -eq 0)

# ========================================================================
# 9-13. Nastroykite naistina stigat do vitrinata
# ========================================================================

$visokPrag = Json @{
    freeShippingThreshold = 9999
    vatRate               = $nastroykiPredi.vatRate
    cutOffHour            = $nastroykiPredi.cutOffHour
    bankName              = $nastroykiPredi.bankName
    bankIban              = $nastroykiPredi.bankIban
    bankBic               = $nastroykiPredi.bankBic
    bankHolder            = $nastroykiPredi.bankHolder
}

[void](Zayavka ($api + '/api/shop/settings') 'PUT' $visokPrag $adminToken)

$kolichka = NovaSesiya
$dobavi = Zayavka ($api + '/api/cart/items') 'POST' `
    (Json @{ productVariantId = $variant; quantity = 1 }) $null $kolichka

$sledVisok = Obekt (Zayavka ($api + '/api/checkout/options') 'GET' $null $null $kolichka).Telo

Otchet '9. Pri visok prag dostavkata NE e bezplatna' `
    ($dobavi.Kod -eq 200 -and $sledVisok.allFree -eq $false) ('kod ' + $dobavi.Kod)

$niszkPrag = Json @{
    freeShippingThreshold = 0.01
    vatRate               = $nastroykiPredi.vatRate
    cutOffHour            = $nastroykiPredi.cutOffHour
    bankName              = $nastroykiPredi.bankName
    bankIban              = $nastroykiPredi.bankIban
    bankBic               = $nastroykiPredi.bankBic
    bankHolder            = $nastroykiPredi.bankHolder
}

[void](Zayavka ($api + '/api/shop/settings') 'PUT' $niszkPrag $adminToken)

$sledNisak = Obekt (Zayavka ($api + '/api/checkout/options') 'GET' $null $null $kolichka).Telo
$metodiSled = KatoSpisak $sledNisak.shipping

$vsichkiBezplatni = $sledNisak.allFree -eq $true
$palnataCenaOstava = $true

foreach ($m in $metodiSled) {
    if ($m.free -eq $true -and $m.fullPrice -le 0 -and $m.freeBecauseOfThreshold -eq $true) {
        $palnataCenaOstava = $false
    }
}

# R114: "Bezplatna" se izpisva SAMO kogato VSICHKI metodi sa bezplatni.
Otchet '10. Prag pod sumata pravi vsichki metodi bezplatni' $vsichkiBezplatni

# Maketat iska zachertana cena do "Bezplatna", za da se vidi spestenoto.
Otchet '11. Palnata cena ostava v tyaloto (zachertanoto chislo)' $palnataCenaOstava

$ddsDevet = Json @{
    freeShippingThreshold = $nastroykiPredi.freeShippingThreshold
    vatRate               = 0.09
    cutOffHour            = $nastroykiPredi.cutOffHour
    bankName              = $nastroykiPredi.bankName
    bankIban              = $nastroykiPredi.bankIban
    bankBic               = $nastroykiPredi.bankBic
    bankHolder            = $nastroykiPredi.bankHolder
}

[void](Zayavka ($api + '/api/shop/settings') 'PUT' $ddsDevet $adminToken)

$sledDDS = Obekt (Zayavka ($api + '/api/checkout/options') 'GET' $null $null $kolichka).Telo

# Cenite v kataloga sa S vklyuchen danak, zatova razbivkata se smyata
# OBRATNO: brutoto e sumata, a ne sumata plyus danak.
$ddsSabira = [math]::Abs(($sledDDS.vat.net + $sledDDS.vat.tax) - $sledDDS.vat.gross) -lt 0.01
$brutoEMezhdinna = [math]::Abs($sledDDS.vat.gross - $sledDDS.subtotal) -lt 0.01

Otchet '12. Stavkata ot nastroykite stiga do razbivkata' `
    ([math]::Abs($sledDDS.vat.rate - 0.09) -lt 0.001) ('stavka ' + $sledDDS.vat.rate)

Otchet '13. Brutoto e mezhdinnata suma, a neto plyus danak dava brutoto' `
    ($ddsSabira -and $brutoEMezhdinna)

VarniNastroykite

# ========================================================================
# 14-19. Admin: metodi na dostavka
# ========================================================================

$kodNaMetoda = $PREFIKS + '-metod'

$sazdavane = Zayavka ($api + '/api/shipping/methods') 'POST' (Json @{
        code             = $kodNaMetoda
        name             = 'Proben metod'
        description      = $null
        carrier          = $null
        price            = 3.4
        freeOver         = $null
        leadTimeDaysMin  = 5
        leadTimeDaysMax  = 2
        requiresOffice   = $false
        isActive         = $true
        sortOrder        = 99
    }) $adminToken

$noviyat = Obekt $sazdavane.Telo

Otchet '14. Administratorat sazdava metod na dostavka (201)' `
    ($sazdavane.Kod -eq 201 -and $null -ne $noviyat) ('kod ' + $sazdavane.Kod)

# Razmeneni srokove ne razhdat prozorec naopaki.
Otchet '15. Razmenenite srokove se opravyat (max se vdiga do min)' `
    ($noviyat.leadTimeDaysMin -eq 5 -and $noviyat.leadTimeDaysMax -eq 5) `
    ('min ' + $noviyat.leadTimeDaysMin + ', max ' + $noviyat.leadTimeDaysMax)

$zaetKod = Zayavka ($api + '/api/shipping/methods') 'POST' (Json @{
        code            = $kodNaMetoda
        name            = 'Vtori sas sashtiya kod'
        price           = 1
        leadTimeDaysMin = 1
        leadTimeDaysMax = 1
        requiresOffice  = $false
        isActive        = $true
        sortOrder       = 100
    }) $adminToken

# Zaet kod e KONFLIKT, ne losha zayavka: zayavkata e validna, sastoyanieto
# na bazata ya otkazva. Sashtoto pravilo kato pri taksonomiyata ot Etap 3.
Otchet '16. Zaet kod dava 409 i kod shipping.code_taken' `
    ($zaetKod.Kod -eq 409 -and (Kod $zaetKod.Telo) -eq 'shipping.code_taken') `
    ('kod ' + $zaetKod.Kod)

$predIzklyuchvane = Obekt (Zayavka ($api + '/api/checkout/options') 'GET' $null $null $gost).Telo
$vidimPredi = (KatoSpisak $predIzklyuchvane.shipping | Where-Object { $_.code -eq $kodNaMetoda })

[void](Zayavka ($api + '/api/shipping/methods/' + $noviyat.id) 'PUT' (Json @{
            code            = $kodNaMetoda
            name            = 'Proben metod'
            price           = 3.4
            leadTimeDaysMin = 1
            leadTimeDaysMax = 2
            requiresOffice  = $false
            isActive        = $false
            sortOrder       = 99
        }) $adminToken)

$sledIzklyuchvane = Obekt (Zayavka ($api + '/api/checkout/options') 'GET' $null $null $gost).Telo
$vidimSled = (KatoSpisak $sledIzklyuchvane.shipping | Where-Object { $_.code -eq $kodNaMetoda })

$vAdmin = (KatoSpisak (Obekt (Zayavka ($api + '/api/shipping/methods') 'GET' $null $adminToken).Telo) |
    Where-Object { $_.code -eq $kodNaMetoda })

# Razlikata mezhdu "skrit" i "iztrit" tryabva da se vizhda.
Otchet '17. Izklyuchen metod izchezva ot vitrinata' `
    ($null -ne $vidimPredi -and $null -eq $vidimSled)

Otchet '18. Izklyucheniyat metod OSTAVA v admin spisaka' ($null -ne $vAdmin)

$iztrivane = Zayavka ($api + '/api/shipping/methods/' + $noviyat.id) 'DELETE' $null $adminToken
$vtoroIztrivane = Zayavka ($api + '/api/shipping/methods/' + $noviyat.id) 'DELETE' $null $adminToken

Otchet '19. Metodat se trie (204) i vtoriyat opit dava 404' `
    ($iztrivane.Kod -eq 204 -and $vtoroIztrivane.Kod -eq 404) `
    ('trie ' + $iztrivane.Kod + ', vtori ' + $vtoroIztrivane.Kod)

# ========================================================================
# 20-23. Pravata i otkazite na nastroykite
# ========================================================================

$bezVhod = Zayavka ($api + '/api/shipping/methods')

Otchet '20. Bez vhod metodite ne se chetat (401)' ($bezVhod.Kod -eq 401) ('kod ' + $bezVhod.Kod)

if ($upravitelToken) {
    $upravitel = Zayavka ($api + '/api/shipping/methods') 'GET' $null $upravitelToken

    # Upravitelyat pipa ceni na produkti, no NE i cenata na dostavkata: tya
    # vazhi za vsyaka porachka i edna greshka v neya pipa celiya magazin.
    Otchet '21. Upravitelyat ne pipa metodite (403)' ($upravitel.Kod -eq 403) ('kod ' + $upravitel.Kod)
}
else {
    Otchet '21. Upravitelyat ne pipa metodite (403)' $false 'vhodat kato upravitel ne stana'
}

$nelepaStavka = Zayavka ($api + '/api/shop/settings') 'PUT' (Json @{
        freeShippingThreshold = $nastroykiPredi.freeShippingThreshold
        vatRate               = 20
        cutOffHour            = 16
    }) $adminToken

# R110: stavkata e DESETICHNA DROB. "20" vmesto "0.20" e nay-veroyatnata
# pechatna greshka tuk i nay-skapata.
Otchet '22. Stavka 20 (vmesto 0.20) se otkazva' `
    ($nelepaStavka.Kod -eq 400 -and (Kod $nelepaStavka.Telo) -eq 'shop.invalid_vat_rate') `
    ('kod ' + $nelepaStavka.Kod + ' / ' + (Kod $nelepaStavka.Telo))

$nelepChas = Zayavka ($api + '/api/shop/settings') 'PUT' (Json @{
        freeShippingThreshold = $nastroykiPredi.freeShippingThreshold
        vatRate               = 0.2
        cutOffHour            = 24
    }) $adminToken

Otchet '23. Chas 24 se otkazva (denonoshtieto svarshva na 23)' `
    ($nelepChas.Kod -eq 400 -and (Kod $nelepChas.Telo) -eq 'shop.invalid_cutoff_hour') `
    ('kod ' + $nelepChas.Kod + ' / ' + (Kod $nelepChas.Telo))

VarniNastroykite

# ========================================================================
# 24-27. Bankovite danni i ofisite
# ========================================================================

$sBanka = Zayavka ($api + '/api/shop/settings') 'PUT' (Json @{
        freeShippingThreshold = $nastroykiPredi.freeShippingThreshold
        vatRate               = $nastroykiPredi.vatRate
        cutOffHour            = $nastroykiPredi.cutOffHour
        bankName              = 'Proba'
        bankIban              = 'BG18 RZBB 9155 1234 5678 90'
        bankBic               = ' rzbbbgsf '
        bankHolder            = 'Pero'
    }) $adminToken

$sledBanka = Obekt $sBanka.Telo

# Horata pishat IBAN na grupi po chetiri, a bankoviyat softuer go iska slyat.
Otchet '24. IBAN se zapisva bez intervali i s glavni bukvi' `
    ($sledBanka.bankIban -eq 'BG18RZBB91551234567890' -and $sledBanka.bankBic -eq 'RZBBBGSF') `
    ([string]$sledBanka.bankIban + ' / ' + [string]$sledBanka.bankBic)

VarniNastroykite

$vanshenId = $PREFIKS + '-ofis-1'
$vanshenAvtomat = $PREFIKS + '-ofis-2'

& sqlcmd -S localhost -d PeroDb -E -I -Q @"
INSERT INTO CourierOffices (Id, Carrier, ExternalId, Name, City, Address, OpeningHours, IsAutomat, IsActive, Latitude, Longitude, CreatedAt, UpdatedAt)
VALUES
 (NEWID(), 'Proba', '$vanshenId', 'Gishe proba', N'$GRAD', N'ul. Probna 1', '09:00-18:00', 0, 1, NULL, NULL, SYSUTCDATETIME(), SYSUTCDATETIME()),
 (NEWID(), 'Proba', '$vanshenAvtomat', 'Avtomat proba', N'$GRAD', N'bul. Proben 2', '24/7', 1, 1, NULL, NULL, SYSUTCDATETIME(), SYSUTCDATETIME());
"@ | Out-Null

$prazno = Zayavka ($api + '/api/checkout/offices?city=')
$praznoSpisak = KatoSpisak (Obekt $prazno.Telo)

# R116: tarsene, ne padasht spisak. Padasht spisak s 400 ofisa e spisak, v
# koyto nikoy ne namira svoya.
Otchet '25. Prazno tarsene na ofis vrashta prazen spisak' `
    ($prazno.Kod -eq 200 -and $praznoSpisak.Count -eq 0) ('broy ' + $praznoSpisak.Count)

$chast = [Uri]::EscapeDataString($GRAD.Substring(0, $GRAD.Length - 1))
$poChast = Zayavka ($api + '/api/checkout/offices?city=' + $chast)
$poChastSpisak = KatoSpisak (Obekt $poChast.Telo)

$sRabotnoVreme = $true

foreach ($o in $poChastSpisak) {
    if ([string]::IsNullOrWhiteSpace([string]$o.openingHours)) { $sRabotnoVreme = $false }
}

Otchet '26. Ofisite se namirat po CHAST ot imeto na grada' `
    ($poChastSpisak.Count -eq 2) ('broy ' + $poChastSpisak.Count)

# Rabotnoto vreme e istinskata prichina za izbora na ofis i e vav vseki red,
# a ne zad oshte edno shtrakane.
Otchet '27. Vseki ofis nosi rabotno vreme' ($poChastSpisak.Count -gt 0 -and $sRabotnoVreme)

$celiyat = [Uri]::EscapeDataString($GRAD)
$samoAvtomati = Zayavka ($api + '/api/checkout/offices?city=' + $celiyat + '&automats=true')
$avtomatiSpisak = KatoSpisak (Obekt $samoAvtomati.Telo)

$vsichkiSaAvtomati = $true

foreach ($o in $avtomatiSpisak) {
    if ($o.isAutomat -ne $true) { $vsichkiSaAvtomati = $false }
}

Otchet '28. Filtarat po avtomati vadi tochno avtomatite' `
    ($avtomatiSpisak.Count -eq 1 -and $vsichkiSaAvtomati) ('broy ' + $avtomatiSpisak.Count)

# ========================================================================
# 29-32. Nachini na plashtane i gravirane
# ========================================================================

$kodNaPlashtane = $PREFIKS + '-plashtane'

$novoPlashtane = Zayavka ($api + '/api/payment/methods') 'POST' (Json @{
        code        = $kodNaPlashtane
        name        = 'Proben nachin'
        description = $null
        surcharge   = 0
        isActive    = $true
        sortOrder   = 99
    }) $adminToken

$plashtaneObekt = Obekt $novoPlashtane.Telo

Otchet '29. Nachinat na plashtane se sazdava (201)' `
    ($novoPlashtane.Kod -eq 201 -and $null -ne $plashtaneObekt) ('kod ' + $novoPlashtane.Kod)

if ($plashtaneObekt) {
    $trie = Zayavka ($api + '/api/payment/methods/' + $plashtaneObekt.id) 'DELETE' $null $adminToken

    Otchet '30. Nachinat na plashtane se trie (204)' ($trie.Kod -eq 204) ('kod ' + $trie.Kod)
}
else {
    Otchet '30. Nachinat na plashtane se trie (204)' $false 'nyama kakvo da se trie'
}

# Gravirane: Etap 10 smyatashe dobavkata, no nyamashe kakvo da ya polzva.
$graviran = Edno @"
SELECT TOP 1 CAST(v.Id AS NVARCHAR(50))
FROM ProductVariants v
JOIN Products p ON p.Id = v.ProductId
WHERE p.Status = 'Published' AND v.IsActive = 1 AND v.Stock >= 1
  AND p.EngravingAllowed = 1 AND p.EngravingExtraDays > 0
ORDER BY v.Price DESC
"@

if ($graviran) {
    $bezGravirane = NovaSesiya
    [void](Zayavka ($api + '/api/cart/items') 'POST' `
        (Json @{ productVariantId = $graviran; quantity = 1 }) $null $bezGravirane)
    $opciiBez = Obekt (Zayavka ($api + '/api/checkout/options') 'GET' $null $null $bezGravirane).Telo

    $sGravirane = NovaSesiya
    [void](Zayavka ($api + '/api/cart/items') 'POST' `
        (Json @{ productVariantId = $graviran; quantity = 1; engravingText = $ZA_MARIYA }) `
            $null $sGravirane)
    $opciiS = Obekt (Zayavka ($api + '/api/checkout/options') 'GET' $null $null $sGravirane).Telo

    $otmesteno = $true

    foreach ($m in (KatoSpisak $opciiS.shipping)) {
        $bezNego = (KatoSpisak $opciiBez.shipping | Where-Object { $_.code -eq $m.code })

        if ($null -eq $bezNego -or
            [string]::Compare([string]$m.deliveryFrom, [string]$bezNego.deliveryFrom) -le 0) {
            $otmesteno = $false
        }
    }

    Otchet '31. Graviraneto otmestva datata napred' `
        ($opciiS.engravingExtraDays -gt 0 -and $otmesteno) `
        ('dni ' + $opciiS.engravingExtraDays)
}
else {
    Otchet '31. Graviraneto otmestva datata napred' $false `
        'nyama publikuvan produkt s gravirane i dopalnitelni dni'
}

$nalozhen = (KatoSpisak $opcii.payment | Where-Object { $_.code -eq 'cod' })

Otchet '32. Nalozheniyat platezh e bez nadcenka (R119)' `
    ($null -ne $nalozhen -and $nalozhen.surcharge -eq 0)

# ========================================================================
# 33-46. Proverki po fayl - reshenia, koito zhiveyat v koda
# ========================================================================

$praznici = Tekst 'backend/src/Pero.Domain/Shipping/BulgarianHolidays.cs'

Otchet '33. Praznicite smyatat PRAVOSLAVNIYA Velikden' `
    ($praznici -match 'PravoslavenVelikden')

$data = Tekst 'backend/src/Pero.Domain/Shipping/DeliveryDate.cs'

Otchet '34. Srokat broi RABOTNI dni, ne kalendarni' `
    ($data -match 'DobaviRabotniDni' -and $data -match 'ERabotenDen')

Otchet '35. Chasat na priklyuchvane otmestva na sledvashtiya den' `
    ($data -match 'chasNaPriklyuchvane')

$dds = Tekst 'backend/src/Pero.Domain/Shipping/VatBreakdown.cs'

# Cenite sa S vklyuchen danak, znachi razbivkata se smyata OBRATNO.
Otchet '36. DDS se smyata OBRATNO ot suma s vklyuchen danak' `
    ($dds -match 'sumaSDanak')

$cena = Tekst 'backend/src/Pero.Domain/Shipping/ShippingPrice.cs'

# Nulata znachi RAZLICHNI neshta na dvete mesta: svoy prag nula e "vinagi
# bezplatna", obsht prag nula e "nyama prag". Test hvana protivorechie mezhdu
# komentara i koda tochno tuk.
Otchet '37. Svoy prag nula i obsht prag nula se razlichavat' `
    ($cena -match 'svoyPrag is null && obshtPrag <= 0m')

Otchet '38. Suma TOCHNO na praga broi za dostignat prag' `
    ($cena -match 'sumaVKolichkata >= prag')

$savmestimost = Tekst 'backend/src/Pero.Domain/Shipping/PaymentCompatibility.cs'

Otchet '39. Savmestimostta nosi i PRICHINA, ne samo otkaz' `
    ($savmestimost -match 'Prichina')

$usluga = Tekst 'backend/src/Pero.Application/Checkout/CheckoutOptionsService.cs'

# Tri otdelni chetenia na edin i sasht malak rechnik sa tri obikolki do
# bazata za vsyako otvaryane na ekrana.
Otchet '40. Trite nastroyki se chetat s EDNA zayavka' `
    ($usluga -match 'NastroykiAsync' -and $usluga -match 'klyuchove\.Contains')

$kontroler = Tekst 'backend/src/Pero.Api/Controllers/CheckoutController.cs'

Otchet '41. Kraynata tochka e anonimna i SAMO chete biskvitkata' `
    ($kontroler -match 'AllowAnonymous' -and $kontroler -match 'Request\.Cookies' -and
        $kontroler -notmatch 'Response\.Cookies')

$adminUsluga = Tekst 'backend/src/Pero.Application/Checkout/ShippingAdminService.cs'

Otchet '42. Kodat se svalya v malki bukvi pri zapis' `
    ($adminUsluga -match 'ToLowerInvariant')

$shopKontroler = Tekst 'backend/src/Pero.Api/Controllers/ShopSettingsController.cs'

Otchet '43. Targovskite nastroyki sa pod politika Admin' `
    ($shopKontroler -match 'Policies\.Admin')

# Onzi kontroler e PUBLICHEN i vrashta samo `Site.` po razreshitelen spisak -
# bankovata smetka, slozhena tam, bi iztekla publichno.
Otchet '44. Nastroykite NE sa v publichniya SettingsController' `
    ($shopKontroler -match 'Route\("api/shop"\)')

$kart = Tekst 'frontend/storefront/src/pages/KolichkaPage.tsx'

# R114: "Bezplatna" SAMO kogato vsichki metodi sa bezplatni.
Otchet '45. Kolichkata kazva "Bezplatna" po allFree, ne po praga' `
    ($kart -match 'allFree')

$produkt = Tekst 'frontend/storefront/src/pages/ProduktPage.tsx'

Otchet '46. Produktovata stranica pokazva nay-rannata data' `
    ($produkt -match 'srokNaDostavka' -and $produkt -match 'redZaSroka')

$admin = Tekst 'frontend/admin/src/App.tsx'
$kartiNastroyki = Tekst 'frontend/admin/src/pages/NastroykiPage.tsx'
$ekranDostavka = Tekst 'frontend/admin/src/pages/DostavkaNastroykiPage.tsx'

# Pravilo ot Etap 5: ekranat vliza v kriteriite s "otvarya se ot menyu ili
# ot tab", ne samo "sashtestvuva".
Otchet '47. Ekranat "Dostavka i plashtane" se otvarya ot kartata v Nastroyki' `
    ($ekranDostavka -ne '' -and $admin -match 'nastroyki/dostavka' -and
        $kartiNastroyki -match 'nastroyki/dostavka')

$ekranMagazin = Tekst 'frontend/admin/src/pages/MagazinNastroykiPage.tsx'

Otchet '48. Ekranat "Magazin" pishe DDS, chas i bankovi danni' `
    ($ekranMagazin -match 'vatRate' -and $ekranMagazin -match 'cutOffHour' -and
        $ekranMagazin -match 'bankIban')

# ========================================================================
# Pochistvane i otchet
# ========================================================================

Write-Host ''
Write-Host 'Pochistvane sled puska...' -ForegroundColor DarkGray
Pochisti
VarniNastroykite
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
