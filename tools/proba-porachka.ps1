# Vremenna proba na sazdavaneto na porachka (Etap 12.3).
# Ne e proverka na etapa - tya idva v 12.10.

[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$api = 'https://localhost:7114'

# Skriptat e CHISTA LATINICA: PowerShell 5.1 chete `.ps1` sas sistemnata
# kodova stranica, a ne UTF-8. Kirilitsa, napisana direktno tuk, chupi dori
# RAZBORA na fayla - parviyat pusk padna s "Unexpected token".
function Duma([int[]]$kodove) { return (-join ($kodove | ForEach-Object { [char]$_ })) }

$IVAN = Duma @(0x0418, 0x0432, 0x0430, 0x043D, 0x0020, 0x0418, 0x0432, 0x0430, 0x043D, 0x043E, 0x0432)
$PLOVDIV = Duma @(0x041F, 0x043B, 0x043E, 0x0432, 0x0434, 0x0438, 0x0432)
$ULICA = Duma @(0x0443, 0x043B, 0x002E, 0x0020, 0x0414, 0x0430, 0x043D, 0x043E, 0x0432, 0x0020, 0x0031, 0x0032)

function Json($o) { return ($o | ConvertTo-Json -Depth 8 -Compress) }

function Zayavka {
    param([string]$adres, [string]$metod = 'GET', [string]$telo = $null, $sesiya = $null)

    $p = @{
        Uri = $adres; Method = $metod; Headers = @{ Accept = 'application/json' }
        UseBasicParsing = $true; TimeoutSec = 60; ErrorAction = 'Stop'
    }
    if ($sesiya) { $p['WebSession'] = $sesiya }
    if ($telo) {
        $p['Body'] = [Text.Encoding]::UTF8.GetBytes($telo)
        $p['ContentType'] = 'application/json; charset=utf-8'
    }

    try {
        $o = Invoke-WebRequest @p
        $surovo = (New-Object IO.StreamReader($o.RawContentStream, [Text.Encoding]::UTF8)).ReadToEnd()
        return [pscustomobject]@{ Kod = [int]$o.StatusCode; Telo = $surovo }
    }
    catch {
        $r = $_.Exception.Response
        if ($r) {
            $ch = New-Object IO.StreamReader($r.GetResponseStream(), [Text.Encoding]::UTF8)
            return [pscustomobject]@{ Kod = [int]$r.StatusCode; Telo = $ch.ReadToEnd() }
        }
        return [pscustomobject]@{ Kod = 0; Telo = $_.Exception.Message }
    }
}

function Obekt([string]$t) { if (-not $t) { return $null }; try { return ($t | ConvertFrom-Json) } catch { return $null } }

$variant = & sqlcmd -S localhost -d PeroDb -E -I -h -1 -W -Q @"
SET NOCOUNT ON;
SELECT TOP 1 CAST(v.Id AS NVARCHAR(50))
FROM ProductVariants v JOIN Products p ON p.Id = v.ProductId
WHERE p.Status = 'Published' AND v.IsActive = 1 AND v.Stock >= 3
ORDER BY v.Price ASC
"@
$variant = ($variant | Where-Object { $_ -and $_.Trim() } | Select-Object -First 1).Trim()

Write-Host ('Variant: ' + $variant)

$nalichnostPredi = (& sqlcmd -S localhost -d PeroDb -E -I -h -1 -W -Q "SET NOCOUNT ON; SELECT Stock FROM ProductVariants WHERE Id = '$variant'" | Where-Object { $_ -and $_.Trim() } | Select-Object -First 1).Trim()
Write-Host ('Nalichnost predi: ' + $nalichnostPredi)

$sesiya = New-Object Microsoft.PowerShell.Commands.WebRequestSession

$dobavi = Zayavka ($api + '/api/cart/items') 'POST' (Json @{ productVariantId = $variant; quantity = 2 }) $sesiya
Write-Host ('Dobavyane: ' + $dobavi.Kod)

$opcii = Obekt (Zayavka ($api + '/api/checkout/options') 'GET' $null $sesiya).Telo

# Do ADRES, ne do ofis: demo ofisite vlizat samo v Development i skriptat na
# Etap 11 gi pochisti sled sebe si. Dostavkata do adres iska grad i ulica -
# tochno drugata polovina na `CheckoutValidation`.
$metod = $opcii.shipping | Where-Object { $_.code -eq 'address' } | Select-Object -First 1
Write-Host ('Metod: ' + $metod.code + ' / ' + $metod.price + ' EUR')

$ofis = $null

$kolichka = Obekt (Zayavka ($api + '/api/cart') 'GET' $null $sesiya).Telo
$obshto = [decimal]$kolichka.subtotal + [decimal]$metod.price
Write-Host ('Ochakvano obshto: ' + $obshto)

$klyuch = [Guid]::NewGuid().ToString('N')

$telo = Json @{
    idempotencyKey = $klyuch
    email          = 'proba12@pero.bg'
    phone          = '0888123456'
    customerName   = $IVAN
    shippingCode   = 'address'
    city           = $PLOVDIV
    street         = $ULICA
    paymentCode    = 'cod'
    acceptedTerms  = $true
    expectedTotal  = $obshto
}

$parva = Zayavka ($api + '/api/orders') 'POST' $telo $sesiya
Write-Host ('Parva porachka: ' + $parva.Kod)
Write-Host $parva.Telo

$vtora = Zayavka ($api + '/api/orders') 'POST' $telo $sesiya
Write-Host ('Vtora sas sashtiya klyuch: ' + $vtora.Kod)

$p1 = Obekt $parva.Telo
$p2 = Obekt $vtora.Telo

if ($p1 -and $p2) {
    Write-Host ('Edin i sasht nomer: ' + ($p1.number -eq $p2.number) + ' (' + $p1.number + ')')
}

$nalichnostSled = (& sqlcmd -S localhost -d PeroDb -E -I -h -1 -W -Q "SET NOCOUNT ON; SELECT Stock FROM ProductVariants WHERE Id = '$variant'" | Where-Object { $_ -and $_.Trim() } | Select-Object -First 1).Trim()
Write-Host ('Nalichnost sled: ' + $nalichnostSled + ' (ochakvano ' + ([int]$nalichnostPredi - 2) + ')')

$sledKolichka = Obekt (Zayavka ($api + '/api/cart') 'GET' $null $sesiya).Telo
Write-Host ('Kolichka sled porachka: ' + $sledKolichka.itemCount + ' artikula')

if ($p1) {
    $chetene = Zayavka ($api + '/api/orders/' + $p1.number + '?token=' + [Uri]::EscapeDataString($p1.token))
    Write-Host ('Chetene s token: ' + $chetene.Kod)

    $bezToken = Zayavka ($api + '/api/orders/' + $p1.number)
    Write-Host ('Chetene BEZ token: ' + $bezToken.Kod + ' (ochakvano 404)')
}
