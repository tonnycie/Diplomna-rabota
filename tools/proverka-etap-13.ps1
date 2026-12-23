#
#   .\tools\proverka-etap-13.ps1
#
# Skriptat iska parolata na testovite profili: vliza kato administrator, za
# da obrabotva porachki i da koregira sklada, i kato redaktor, za da provery
# che toy NE vizhda porachkite.
#   .\tools\proverka-etap-13.ps1 -Parola '...'
#
# Vsichko, koeto sazdava, nosi `p13` v koda ili v imeyla, i se trie i PREDI,
# i SLED puska. Nalichnostta na varianta se VRASHTA kakvato e bila, a s neya i
# pragat mu: skript, koyto ostavya sklada s tri broyki po-malko, e po-losh ot
# lipsvasht skript.
#
# Kniga na dvizheniyata: redovete sas `p13` porachki se triyat zaedno s tyah.
# Rachnite korekcii na skripta se poznavat po prichinata, koyato zapochva s
# `p13`.
#
# Kray na proverkite po HTTP skriptat SPIRA Pero.Api: inache bildat pada s
# MSB3027, zashtoto varvyashtiyat process darzhi DLL-ite.
#
# Skriptat e CHISTA LATINICA (zasada 19 ot Etap 12): PowerShell 5.1 chete
# `.ps1` sas sistemnata kodova stranica, a ne UTF-8, i kirilitsa, napisana
# pryako tuk, chupi dori RAZBORA. Kirilskite dumi se sglobyavat ot kodove
# (`Duma`).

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

# ZASADA 10 (ot Etap 11): `Invoke-WebRequest` dekodira tyaloto po `charset` ot
# `Content-Type`. ASP.NET Core vrashta `application/json` BEZ charset, a toy po
# RFC znachi ISO-8859-1 - i kirilitsata izliza razvalena. Zatova tyaloto se
# chete ot `RawContentStream` s izrichen UTF-8.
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
        $tyalo = [Text.Encoding]::UTF8.GetString($o.RawContentStream.ToArray())

        return [pscustomobject]@{ Kod = [int]$o.StatusCode; Telo = $tyalo; Zaglavki = $o.Headers }
    }
    catch {
        $otg = $_.Exception.Response

        if ($otg) {
            $tyalo = ''

            try {
                $potok = $otg.GetResponseStream()
                $chetec = New-Object System.IO.StreamReader($potok, [Text.Encoding]::UTF8)
                $tyalo = $chetec.ReadToEnd()
            }
            catch { }

            return [pscustomobject]@{ Kod = [int]$otg.StatusCode; Telo = $tyalo; Zaglavki = $null }
        }

        return [pscustomobject]@{ Kod = 0; Telo = $_.Exception.Message; Zaglavki = $null }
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
# izliza PRAZNO, ne 1. Vodeshtata zapetaya pravi masiv ot masiva.
function KatoSpisak($stoynost) {
    if ($null -eq $stoynost) { return , @() }
    return , [object[]]$stoynost
}

function Edno([string]$zayavka) {
    $red = & sqlcmd -S localhost -d PeroDb -E -I -h -1 -W -Q ("SET NOCOUNT ON; " + $zayavka)

    return ($red | Where-Object { $_ -and $_.Trim() -ne '' } | Select-Object -First 1)
}

function Izpalni([string]$zayavka) {
    & sqlcmd -S localhost -d PeroDb -E -I -Q $zayavka | Out-Null
}

Write-Host ''
Write-Host 'Etap 13 - sklad i obrabotka na porachki' -ForegroundColor Cyan
Write-Host ''

$parola = $Parola

if (-not $parola) {
    $taen = Read-Host 'Parola na testovite profili' -AsSecureString
    $ukazatel = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($taen)
    $parola = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($ukazatel)
    [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($ukazatel)
}

if ([string]::IsNullOrWhiteSpace($parola)) {
    Write-Host 'Bez parola proverkite nyamat smisal.' -ForegroundColor Red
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

$redaktorToken = Token 'redaktor@pero.bg' $parola
$upravitelToken = Token 'upravitel@pero.bg' $parola

$PREFIKS = 'p13'

$IVAN = Duma @(0x0418, 0x0432, 0x0430, 0x043D, 0x0020, 0x041F, 0x0435, 0x0442, 0x0440, 0x043E, 0x0432)
$SOFIA = Duma @(0x0421, 0x043E, 0x0444, 0x0438, 0x044F)
$ULICA = Duma @(0x0443, 0x043B, 0x002E, 0x0020, 0x0420, 0x0430, 0x043A, 0x043E, 0x0432, 0x0441, 0x043A, 0x0438, 0x0020, 0x0031, 0x0032)
$ETAP_13 = Duma @(0x0415, 0x0442, 0x0430, 0x043F, 0x0020, 0x0031, 0x0033)
$NE_E_DANACHNA = Duma @(0x043D, 0x0435, 0x0020, 0x0435, 0x0020, 0x0434, 0x0430, 0x043D, 0x044A, 0x0447, 0x043D, 0x0430)

# --- Pochistvane --------------------------------------------------------
#
# Porachkite na skripta se poznavat po imeyla. Knigata na dvizheniyata e
# append-only, no redovete, VARZANI za tezi porachki, si otivat s tyah - inache
# sborat na knigata prestava da savpada sas `Stock`, a tochno tova e kriteriy 2.

function Pochisti {
    Izpalni @"
UPDATE v SET Stock = Stock + r.Broy
FROM ProductVariants v
JOIN (
    SELECT m.ProductVariantId, -SUM(m.Quantity) AS Broy
    FROM StockMovements m
    JOIN Orders o ON o.Id = m.OrderId
    WHERE o.Email LIKE '$PREFIKS-%'
    GROUP BY m.ProductVariantId
) r ON r.ProductVariantId = v.Id;

UPDATE v SET Stock = v.Stock - r.Broy
FROM ProductVariants v
JOIN (
    SELECT m.ProductVariantId, SUM(m.Quantity) AS Broy
    FROM StockMovements m
    WHERE m.OrderId IS NULL AND m.Reason LIKE '$PREFIKS-%'
    GROUP BY m.ProductVariantId
) r ON r.ProductVariantId = v.Id;

DELETE FROM StockMovements WHERE OrderId IN (SELECT Id FROM Orders WHERE Email LIKE '$PREFIKS-%');
DELETE FROM StockMovements WHERE OrderId IS NULL AND Reason LIKE '$PREFIKS-%';
DELETE FROM OrderNotes WHERE OrderId IN (SELECT Id FROM Orders WHERE Email LIKE '$PREFIKS-%');
DELETE FROM OrderStatusHistory WHERE OrderId IN (SELECT Id FROM Orders WHERE Email LIKE '$PREFIKS-%');
DELETE FROM CouponRedemptions WHERE OrderId IN (SELECT Id FROM Orders WHERE Email LIKE '$PREFIKS-%');
DELETE FROM IdempotencyKeys WHERE OrderId IN (SELECT Id FROM Orders WHERE Email LIKE '$PREFIKS-%');
DELETE FROM OrderItems WHERE OrderId IN (SELECT Id FROM Orders WHERE Email LIKE '$PREFIKS-%');
DELETE FROM Orders WHERE Email LIKE '$PREFIKS-%';
DELETE FROM EmailOutbox WHERE [To] LIKE '$PREFIKS-%';
DELETE FROM ShippingMethods WHERE Code LIKE '$PREFIKS-%';
DELETE FROM PaymentMethods WHERE Code LIKE '$PREFIKS-%';
DELETE FROM CartItems WHERE CartId IN (SELECT Id FROM Carts WHERE UserId IS NULL);
DELETE FROM Carts WHERE UserId IS NULL;
"@
}

Pochisti

# --- Probniyat variant ----------------------------------------------------

$variantId = Edno "SELECT TOP 1 CONVERT(varchar(36), Id) FROM ProductVariants WHERE IsActive = 1 AND Stock > 0 ORDER BY Stock DESC;"

if (-not $variantId) {
    Write-Host 'Nyama aktiven variant s nalichnost - seedat li e puskan?' -ForegroundColor Red
    exit 1
}

function Nalichnost { return [int](Edno "SELECT Stock FROM ProductVariants WHERE Id = '$variantId';") }
function Prag { return (Edno "SELECT ISNULL(CONVERT(varchar(12), LowStockThreshold), '') FROM ProductVariants WHERE Id = '$variantId';") }

$nalichnostPredi = Nalichnost
$pragPredi = Prag

Izpalni "UPDATE ProductVariants SET Stock = 20, LowStockThreshold = NULL WHERE Id = '$variantId';"

# --- 1-4. Pravo na dostap -------------------------------------------------

Write-Host 'Pravo na dostap' -ForegroundColor Yellow

$bezVhod = Zayavka ($api + '/api/stock')
Otchet '1. Bez vhod skladat vrashta 401' ($bezVhod.Kod -eq 401) "kod: $($bezVhod.Kod)"

if ($redaktorToken) {
    $redSklad = Zayavka ($api + '/api/stock') 'GET' $null $redaktorToken
    Otchet '2. Redaktorat ne pipa sklada (403)' ($redSklad.Kod -eq 403) "kod: $($redSklad.Kod)"

    $redPorachki = Zayavka ($api + '/api/orders/admin') 'GET' $null $redaktorToken
    Otchet '3. Redaktorat ne vizhda porachkite (403)' ($redPorachki.Kod -eq 403) "kod: $($redPorachki.Kod)"
}
else {
    Otchet '2. Redaktorat ne pipa sklada (403)' $false 'vhodat kato redaktor ne stana'
    Otchet '3. Redaktorat ne vizhda porachkite (403)' $false 'vhodat kato redaktor ne stana'
}

if ($upravitelToken) {
    $upSklad = Zayavka ($api + '/api/stock?pageSize=5') 'GET' $null $upravitelToken
    Otchet '4. Upravitelyat chete sklada' ($upSklad.Kod -eq 200) "kod: $($upSklad.Kod)"
}
else {
    Otchet '4. Upravitelyat chete sklada' $false 'vhodat kato upravitel ne stana'
}

# --- 5-9. Sklad: spisak, korekciya, otpisvane ------------------------------

Write-Host ''
Write-Host 'Sklad' -ForegroundColor Yellow

$spisak = Zayavka ($api + "/api/stock?pageSize=200") 'GET' $null $adminToken
$spisakTyalo = Obekt $spisak.Telo
$redovete = KatoSpisak $spisakTyalo.items
$nashiyat = $redovete | Where-Object { $_.productVariantId -eq $variantId } | Select-Object -First 1

Otchet '5. Spisakat varshta nashiya variant' ($null -ne $nashiyat) "redove: $($redovete.Count)"
Otchet '6. Redat nosi etiket na varianta' ($nashiyat -and -not [string]::IsNullOrWhiteSpace($nashiyat.variantLabel)) ''

$korekciya = Zayavka ($api + "/api/stock/$variantId/adjust") 'POST' `
    (Json @{ newStock = 25; reason = "$PREFIKS-prebroyavane" }) $adminToken

Otchet '7. Korekciyata minava' ($korekciya.Kod -eq 200) "kod: $($korekciya.Kod)"
Otchet '8. Korekciyata smeni chisloto' ((Nalichnost) -eq 25) "nalichnost: $(Nalichnost)"

$bezPrichina = Zayavka ($api + "/api/stock/$variantId/adjust") 'POST' `
    (Json @{ newStock = 30; reason = '   ' }) $adminToken

Otchet '9. Korekciya bez prichina se otkazva' `
    (($bezPrichina.Kod -eq 400) -and ((Kod $bezPrichina.Telo) -eq 'stock.reason_required')) `
    "kod: $($bezPrichina.Kod) / $(Kod $bezPrichina.Telo)"

$podNulata = Zayavka ($api + "/api/stock/$variantId/write-off") 'POST' `
    (Json @{ quantity = 999; reason = "$PREFIKS-izgubena" }) $adminToken

Otchet '10. Otpisvane pod nulata dava 409' `
    (($podNulata.Kod -eq 409) -and ((Kod $podNulata.Telo) -eq 'stock.negative_result')) `
    "kod: $($podNulata.Kod) / $(Kod $podNulata.Telo)"

$dvizheniya = Zayavka ($api + "/api/stock/$variantId/movements") 'GET' $null $adminToken
$knigata = KatoSpisak (Obekt $dvizheniya.Telo)
$poslednoto = $knigata | Select-Object -First 1

Otchet '11. Korekciyata ostavi red v knigata' `
    ($poslednoto -and $poslednoto.kind -eq 'Adjustment' -and $poslednoto.stockAfter -eq 25) `
    "vid: $($poslednoto.kind), sled: $($poslednoto.stockAfter)"

Otchet '12. Redat nosi prichinata i avtora' `
    ($poslednoto -and $poslednoto.reason -like "$PREFIKS-*" -and $poslednoto.userEmail -eq 'admin@pero.bg') `
    "prichina: $($poslednoto.reason), avtor: $($poslednoto.userEmail)"

# --- 13. Sborat na knigata savpada sas Stock -------------------------------

$razminavane = Edno @"
SELECT COUNT(*)
FROM ProductVariants v
JOIN (
    SELECT ProductVariantId, MAX(CreatedAt) AS Posledno
    FROM StockMovements
    GROUP BY ProductVariantId
) p ON p.ProductVariantId = v.Id
JOIN StockMovements m ON m.ProductVariantId = p.ProductVariantId AND m.CreatedAt = p.Posledno
WHERE m.StockAfter <> v.Stock;
"@

Otchet '13. Poslednoto dvizhenie savpada sas Stock na varianta' `
    ([int]$razminavane -eq 0) "razminavaniya: $razminavane"

# --- 14-20. Porachka i rabotniyat potok ------------------------------------

Write-Host ''
Write-Host 'Porachka i rabotniyat potok' -ForegroundColor Yellow

function Porachay([int]$broy) {
    $sesiya = NovaSesiya

    $dobavyane = Zayavka ($api + '/api/cart/items') 'POST' `
        (Json @{ productVariantId = $variantId; quantity = $broy }) $null $sesiya

    if ($dobavyane.Kod -ne 200) { return $null }

    $opcii = Zayavka ($api + '/api/checkout/options') 'GET' $null $null $sesiya
    $izbor = Obekt $opcii.Telo
    $metod = (KatoSpisak $izbor.shipping) | Where-Object { $_.code -eq 'address' } | Select-Object -First 1

    if (-not $metod) { return $null }

    $imeyl = "$PREFIKS-$([guid]::NewGuid().ToString('N'))@pero.test"

    $telo = Json @{
        idempotencyKey = [guid]::NewGuid().ToString('N')
        email          = $imeyl
        phone          = '0888 123 456'
        customerName   = $IVAN
        shippingCode   = 'address'
        courierOfficeId = $null
        city           = $SOFIA
        street         = $ULICA
        postalCode     = '1000'
        note           = $null
        paymentCode    = 'cod'
        couponCode     = $null
        wantsInvoice   = $false
        companyName    = $null
        vatNumber      = $null
        companyDetails = $null
        acceptedTerms  = $true
        expectedTotal  = ($izbor.subtotal + $metod.price)
    }

    $otgovor = Zayavka ($api + '/api/orders') 'POST' $telo $null $sesiya

    if ($otgovor.Kod -ne 201) { return $null }

    $sazdadena = Obekt $otgovor.Telo

    return [pscustomobject]@{
        Id     = [string]$sazdadena.id
        Nomer  = [string]$sazdadena.number
        Token  = [string]$sazdadena.token
        Imeyl  = $imeyl
    }
}

Izpalni "UPDATE ProductVariants SET Stock = 20 WHERE Id = '$variantId';"

$predi = Nalichnost
$porachka = Porachay 3

Otchet '14. Porachkata se pravi' ($null -ne $porachka) ''

if (-not $porachka) {
    Write-Host 'Bez porachka ostanaloto nyama smisal.' -ForegroundColor Red
    Pochisti
    Izpalni "UPDATE ProductVariants SET Stock = $nalichnostPredi WHERE Id = '$variantId';"
    exit 1
}

Otchet '15. Porachkata svali nalichnostta' ((Nalichnost) -eq ($predi - 3)) `
    "predi: $predi, sega: $(Nalichnost)"

$dvizheniyaSled = KatoSpisak (Obekt (Zayavka ($api + "/api/stock/$variantId/movements") 'GET' $null $adminToken).Telo)
$otPorachka = $dvizheniyaSled | Where-Object { $_.orderNumber -eq $porachka.Nomer } | Select-Object -First 1

Otchet '16. Porachkata ostavi dvizhenie, varzano za neya' `
    ($otPorachka -and $otPorachka.kind -eq 'Order' -and $otPorachka.quantity -eq -3) `
    "vid: $($otPorachka.kind), promyana: $($otPorachka.quantity)"

$detail = Obekt (Zayavka ($api + "/api/orders/admin/$($porachka.Id)") 'GET' $null $adminToken).Telo

Otchet '17. Detailat nosi vazmozhnite prehodi' `
    (((KatoSpisak $detail.vazmozhni) -contains 'Accepted') -and ((KatoSpisak $detail.vazmozhni) -contains 'Cancelled')) `
    "vazmozhni: $($detail.vazmozhni -join ', ')"

Otchet '18. Novata porachka nyama faktura' ($null -eq $detail.invoiceNumber) `
    "nomer: $($detail.invoiceNumber)"

$prezStapka = Zayavka ($api + "/api/orders/admin/$($porachka.Id)/status") 'POST' `
    (Json @{ status = 'Delivered'; note = $null }) $adminToken

Otchet '19. Prehod prez stapka se otkazva s 409' `
    (($prezStapka.Kod -eq 409) -and ((Kod $prezStapka.Telo) -eq 'order.invalid_transition')) `
    "kod: $($prezStapka.Kod) / $(Kod $prezStapka.Telo)"

$priemane = Zayavka ($api + "/api/orders/admin/$($porachka.Id)/status") 'POST' `
    (Json @{ status = 'Accepted'; note = $null }) $adminToken

$sledPriemane = Obekt $priemane.Telo

Otchet '20. Priemaneto minava' ($priemane.Kod -eq 200) "kod: $($priemane.Kod)"
Otchet '21. Prietata porachka veche ima faktura' `
    (-not [string]::IsNullOrWhiteSpace($sledPriemane.invoiceNumber)) `
    "nomer: $($sledPriemane.invoiceNumber)"

Otchet '22. Dnevnikat nosi i razhdaneto, i priemaneto' `
    ((KatoSpisak $sledPriemane.istoriya).Count -ge 2) `
    "redove: $((KatoSpisak $sledPriemane.istoriya).Count)"

$bezTovaritelnica = Zayavka ($api + "/api/orders/admin/$($porachka.Id)/status") 'POST' `
    (Json @{ status = 'Shipped'; note = $null }) $adminToken

Otchet '23. Izprashtane bez tovaritelnica se otkazva' `
    (($bezTovaritelnica.Kod -eq 409) -and ((Kod $bezTovaritelnica.Telo) -eq 'order.tracking_required')) `
    "kod: $($bezTovaritelnica.Kod) / $(Kod $bezTovaritelnica.Telo)"

$sledOtkaza = Obekt (Zayavka ($api + "/api/orders/admin/$($porachka.Id)") 'GET' $null $adminToken).Telo

Otchet '24. Otkazaniyat prehod ne e mrudnal sastoyanieto' `
    ($sledOtkaza.red.status -eq 'Accepted') "sastoyanie: $($sledOtkaza.red.status)"

$tovaritelnica = Zayavka ($api + "/api/orders/admin/$($porachka.Id)/tracking") 'POST' `
    (Json @{ trackingNumber = "$PREFIKS-AB123"; carrier = $null }) $adminToken

Otchet '25. Tovaritelnicata se zapisva' ($tovaritelnica.Kod -eq 200) "kod: $($tovaritelnica.Kod)"

$izprashtane = Zayavka ($api + "/api/orders/admin/$($porachka.Id)/status") 'POST' `
    (Json @{ status = 'Shipped'; note = $null }) $adminToken

Otchet '26. S tovaritelnica izprashtaneto minava' ($izprashtane.Kod -eq 200) "kod: $($izprashtane.Kod)"

# --- 27-29. Pismata --------------------------------------------------------

Write-Host ''
Write-Host 'Pismata' -ForegroundColor Yellow

function BroyPisma([string]$imeyl, [string]$vid) {
    return [int](Edno "SELECT COUNT(*) FROM EmailOutbox WHERE [To] = '$imeyl' AND Kind = '$vid';")
}

Otchet '27. Pri priemane klientat poluchava pismo' `
    ((BroyPisma $porachka.Imeyl 'order.accepted') -eq 1) ''

Otchet '28. Pri izprashtane - vtoro pismo' `
    ((BroyPisma $porachka.Imeyl 'order.shipped') -eq 1) ''

$dostavka = Zayavka ($api + "/api/orders/admin/$($porachka.Id)/status") 'POST' `
    (Json @{ status = 'Delivered'; note = $null }) $adminToken

$vsichkiPisma = [int](Edno "SELECT COUNT(*) FROM EmailOutbox WHERE [To] = '$($porachka.Imeyl)';")

Otchet '29. Pri dostavka MALCHI (R152)' `
    (($dostavka.Kod -eq 200) -and ($vsichkiPisma -eq 3)) `
    "pisma: $vsichkiPisma (chakani 3: placed, accepted, shipped)"

# --- 30-32. Fakturata ------------------------------------------------------

Write-Host ''
Write-Host 'Fakturata' -ForegroundColor Yellow

$faktura = Zayavka ($api + "/api/orders/$($porachka.Nomer)/faktura?token=$($porachka.Token)") 'GET' $null $null $null 'text/html'

Otchet '30. Fakturata se otvarya s token za gost' ($faktura.Kod -eq 200) "kod: $($faktura.Kod)"

Otchet '31. Fakturata e pechataema i kazva kakvo NE e' `
    (($faktura.Telo -match 'window\.print') -and ($faktura.Telo -match '@media print') -and ($faktura.Telo -match $NE_E_DANACHNA)) ''

$bezToken = Zayavka ($api + "/api/orders/$($porachka.Nomer)/faktura") 'GET' $null $null $null 'text/html'

Otchet '32. Bez token fakturata vrashta 404' ($bezToken.Kod -eq 404) "kod: $($bezToken.Kod)"

# --- 33-36. Otkaz i varnata nalichnost -------------------------------------

Write-Host ''
Write-Host 'Otkaz i varnata nalichnost' -ForegroundColor Yellow

$vtora = Porachay 2

if ($vtora) {
    $predOtkaza = Nalichnost

    $otkaz = Zayavka ($api + "/api/orders/admin/$($vtora.Id)/status") 'POST' `
        (Json @{ status = 'Cancelled'; note = "$PREFIKS-proba" }) $adminToken

    $sledOtkazvaneto = Obekt $otkaz.Telo

    Otchet '33. Otkazat minava' ($otkaz.Kod -eq 200) "kod: $($otkaz.Kod)"
    Otchet '34. Otkazat varna nalichnostta' ((Nalichnost) -eq ($predOtkaza + 2)) `
        "predi: $predOtkaza, sega: $(Nalichnost)"

    $vrashtane = (KatoSpisak $sledOtkazvaneto.dvizheniya) | Where-Object { $_.kind -eq 'Cancel' } | Select-Object -First 1

    Otchet '35. Knigata nosi dvizhenie Cancel' `
        ($vrashtane -and $vrashtane.quantity -eq 2) "promyana: $($vrashtane.quantity)"

    Otchet '36. Klientat poluchava pismo za otkaza' `
        ((BroyPisma $vtora.Imeyl 'order.cancelled') -eq 1) ''

    Otchet '37. Otkazanata porachka e priklyuchila' `
        ((KatoSpisak $sledOtkazvaneto.vazmozhni).Count -eq 0) `
        "vazmozhni: $($sledOtkazvaneto.vazmozhni -join ', ')"
}
else {
    foreach ($nomer in 33..37) { Otchet "$nomer. Otkaz" $false 'vtorata porachka ne se napravi' }
}

# --- 38-41. Spisak i filtri ------------------------------------------------

Write-Host ''
Write-Host 'Spisak i filtri' -ForegroundColor Yellow

$poNomer = Obekt (Zayavka ($api + "/api/orders/admin?q=$($porachka.Nomer)") 'GET' $null $adminToken).Telo

Otchet '38. Tarseneto namira po nomer' `
    ((KatoSpisak $poNomer.items).Count -eq 1) "redove: $((KatoSpisak $poNomer.items).Count)"

# Imeylat se podava NEEKRANIRAN: `Invoke-WebRequest` prekodira `%` oshte vednaz
# i `%40` stava `%2540` - tarseneto tragva s drug niz, a otkazat izglezhda kato
# greshka v tarseneto.
$poImeyl = Obekt (Zayavka ($api + "/api/orders/admin?q=$($porachka.Imeyl)") 'GET' $null $adminToken).Telo

$namereni = @((KatoSpisak $poImeyl.items) | Where-Object { $_.number -eq $porachka.Nomer })

Otchet '39. Tarseneto namira po imeyl' ($namereni.Count -eq 1) `
    "namereni: $($namereni.Count), total: $($poImeyl.total), imeyl: $($porachka.Imeyl)"

$dnes = (Get-Date).ToString('yyyy-MM-dd')
$sFiltri = Obekt (Zayavka ($api + "/api/orders/admin?q=$($porachka.Nomer)&status=Delivered&from=$dnes&to=$dnes") 'GET' $null $adminToken).Telo

Otchet '40. Filtrite po sastoyanie i period rabotyat zaedno' `
    ((KatoSpisak $sFiltri.items).Count -eq 1) "redove: $((KatoSpisak $sFiltri.items).Count)"

$grehen = Obekt (Zayavka ($api + "/api/orders/admin?q=$($porachka.Nomer)&status=New") 'GET' $null $adminToken).Telo

Otchet '41. Filtar po drugo sastoyanie ya izklyuchva' `
    ((KatoSpisak $grehen.items).Count -eq 0) "redove: $((KatoSpisak $grehen.items).Count)"

# --- 42-44. Dalgat ot Etap 11 ----------------------------------------------

Write-Host ''
Write-Host 'Metod s porachki ne se trie (dalg 32)' -ForegroundColor Yellow

$polzvan = Edno "SELECT TOP 1 CONVERT(varchar(36), Id) FROM ShippingMethods WHERE Code = 'address';"

$triene = Zayavka ($api + "/api/shipping/methods/$polzvan") 'DELETE' $null $adminToken

Otchet '42. Metod s porachki dava 409' `
    (($triene.Kod -eq 409) -and ((Kod $triene.Telo) -eq 'shipping.method_in_use')) `
    "kod: $($triene.Kod) / $(Kod $triene.Telo)"

$oshteGoIma = Edno "SELECT COUNT(*) FROM ShippingMethods WHERE Id = '$polzvan';"

Otchet '43. Otkazat ne trie napolovina' ([int]$oshteGoIma -eq 1) ''

$novMetod = Zayavka ($api + '/api/shipping/methods') 'POST' (Json @{
    code = "$PREFIKS-svoboden"
    name = 'Proben'
    description = $null
    carrier = $null
    price = 3.4
    freeOver = $null
    leadTimeDaysMin = 1
    leadTimeDaysMax = 2
    requiresOffice = $false
    isActive = $false
    sortOrder = 99
}) $adminToken

if ($novMetod.Kod -eq 201) {
    $novId = (Obekt $novMetod.Telo).id
    $trieneNaSvobodniya = Zayavka ($api + "/api/shipping/methods/$novId") 'DELETE' $null $adminToken

    Otchet '44. Metod bez porachki se trie' ($trieneNaSvobodniya.Kod -eq 204) `
        "kod: $($trieneNaSvobodniya.Kod)"
}
else {
    Otchet '44. Metod bez porachki se trie' $false "sazdavaneto padna: $($novMetod.Kod)"
}

# --- 45-46. Belezhki -------------------------------------------------------

Write-Host ''
Write-Host 'Belezhki' -ForegroundColor Yellow

$belezhka = Zayavka ($api + "/api/orders/admin/$($porachka.Id)/notes") 'POST' `
    (Json @{ text = "$PREFIKS-vatreshna belezhka" }) $adminToken

$sledBelezhkata = Obekt $belezhka.Telo

Otchet '45. Belezhkata se dobavya s avtor' `
    (($belezhka.Kod -eq 200) -and (((KatoSpisak $sledBelezhkata.belezhki) | Select-Object -First 1).userEmail -eq 'admin@pero.bg')) `
    "kod: $($belezhka.Kod)"

$prazna = Zayavka ($api + "/api/orders/admin/$($porachka.Id)/notes") 'POST' `
    (Json @{ text = '   ' }) $adminToken

Otchet '46. Prazna belezhka se otkazva' ($prazna.Kod -eq 400) "kod: $($prazna.Kod)"

# --- Spirane na API-to -----------------------------------------------------

Write-Host ''
Write-Host 'Spirane na Pero.Api predi bilda...' -ForegroundColor DarkGray

Get-Process -Name Pero.Api -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Seconds 2

# --- 47-49. Testove --------------------------------------------------------

Write-Host ''
Write-Host 'Testove' -ForegroundColor Yellow

Push-Location (Join-Path $hranilishte 'backend')
$izhod = & dotnet test Pero.slnx --nologo 2>&1 | Out-String
Pop-Location

$edinichni = 0
$integracionni = 0

foreach ($red in ($izhod -split "`n")) {
    if ($red -match 'Passed:\s+(\d+).*Pero\.UnitTests') { $edinichni = [int]$Matches[1] }
    if ($red -match 'Passed:\s+(\d+).*Pero\.IntegrationTests') { $integracionni = [int]$Matches[1] }
}

$padnali = ($izhod -match 'Failed:\s+[1-9]')

Otchet '47. Vsichki testove sa zeleni' (-not $padnali) 'ima padnali testove'

# Etap 12 ostavi 667 edinichni i 525 integracionni. Kriteriy 17 iska poneje
# 90 novi, ot koito 40 edinichni za pravilata.
Otchet '48. Poneje 40 novi edinichni testa' (($edinichni - 667) -ge 40) `
    "edinichni: $edinichni (bili 667)"

Otchet '49. Poneje 90 novi testa obshto' ((($edinichni - 667) + ($integracionni - 525)) -ge 90) `
    "obshto novi: $(($edinichni - 667) + ($integracionni - 525))"

# --- 50-54. Kod i dokumentaciya --------------------------------------------

Write-Host ''
Write-Host 'Kod i dokumentaciya' -ForegroundColor Yellow

$smeseni = & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'smeseni-azbuki.ps1') | Out-String

Otchet '50. Nyama smeseni azbuki' ($smeseni -match 'smeseni:\s*0') $smeseni.Trim()

$apiDok = Tekst 'docs/api.md'

Otchet '51. docs/api.md opisva /api/stock' ($apiDok -match '/api/stock') ''
Otchet '52. docs/api.md opisva /api/orders/admin' ($apiDok -match '/api/orders/admin') ''

$dnevnik = Tekst 'docs/dnevnik.md'

Otchet '53. docs/dnevnik.md nosi Etap 13' ($dnevnik -match $ETAP_13) ''

$planat = Tekst 'docs/plan.md'

Otchet '54. docs/plan.md otbelyazva Etap 13' ($planat -match $ETAP_13) ''

$panel = Tekst 'frontend/admin/src/App.tsx'

Otchet '55. Zaglushkata na /porachki otpadna' `
    (($panel -match 'PorachkiPage') -and ($panel -match 'SkladPage')) ''

# --- Pochistvane i otchet --------------------------------------------------

Write-Host ''
Write-Host 'Pochistvane...' -ForegroundColor DarkGray

Pochisti

$vrashtanePrag = if ($pragPredi) { $pragPredi } else { 'NULL' }

Izpalni "UPDATE ProductVariants SET Stock = $nalichnostPredi, LowStockThreshold = $vrashtanePrag WHERE Id = '$variantId';"

$nalichnostSled = Nalichnost

Write-Host ''

if ($script:uspeh -eq $script:obshto) {
    Write-Host ("Etap 13: $($script:uspeh) ot $($script:obshto)") -ForegroundColor Green
}
else {
    Write-Host ("Etap 13: $($script:uspeh) ot $($script:obshto)") -ForegroundColor Red
}

Write-Host ("Nalichnost na probniya variant: $nalichnostPredi -> $nalichnostSled") -ForegroundColor DarkGray
Write-Host ''

if ($script:uspeh -ne $script:obshto) { exit 1 }
