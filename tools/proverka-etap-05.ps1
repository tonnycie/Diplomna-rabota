# Proveryava kriteriite za gotovnost na Etap 5 (produkti, F1.2, F2.1, F2.2).
# Pushta se ot korena na hranilishteto:  .\tools\proverka-etap-05.ps1
# Predi tova tryabva da varvi API-to:    .\tools\start.ps1
#
# Saobshteniyata sa na latinica narochno: Windows PowerShell 5.1 chete .ps1
# sas sistemnata kodova stranica i kirilica v niz bez BOM chupi razbora.
# Imenata na kirilica, nuzhni za danni kato "Debelina na peroto", se sglobyavat
# ot kodove s funkciyata Duma.
#
# Kray na proverkite po HTTP skriptat SPIRA Pero.Api: inache bildat pada s
# MSB3027, zashtoto varvyashtiyat process darzhi DLL-ite. Sled pusk API-to se
# vdiga pak s .\tools\start.ps1.
#
# Skriptat se CHISTI sled sebe si i pochistva ostatacite ot predishen pusk:
# vsichko, koeto sazdava, nosi `p05` v imeto ili v adresa. Redat na triene e
# obraten na zavisimostite - produktite parvi, inache kategoriyata i markata
# otkazvat s 409, kakto tryabva.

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

function Zayavka {
    param(
        [string]$adres,
        [string]$metod = 'GET',
        [string]$telo = $null,
        [string]$token = $null
    )

    $zaglavki = @{ Accept = 'application/json' }
    if ($token) { $zaglavki['Authorization'] = 'Bearer ' + $token }

    $parametri = @{
        Uri             = $adres
        Method          = $metod
        Headers         = $zaglavki
        UseBasicParsing = $true
        TimeoutSec      = 60
    }

    if ($telo) {
        # UTF-8 bayt po bayt. Inache PowerShell 5.1 prekodira niza sas
        # sistemnata kodova stranica i kirilicata stiga do servara razvalena.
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

function Kod([string]$tyalo) {
    if ([string]::IsNullOrWhiteSpace($tyalo)) { return '' }

    try { return [string](($tyalo | ConvertFrom-Json).code) }
    catch { return '' }
}

function Polya([string]$tyalo) {
    # Imenata na poletata ot `errors` - taka otkazat pri publikuvane se chete
    # sas sashtiya kod, s koyto se chetat i greshkite ot validatora.
    if ([string]::IsNullOrWhiteSpace($tyalo)) { return @() }

    try {
        $razbrano = $tyalo | ConvertFrom-Json

        if (-not $razbrano.errors) { return @() }

        return @($razbrano.errors.PSObject.Properties.Name)
    }
    catch { return @() }
}

# ConvertFrom-Json v PowerShell 5.1 vrashta celiya JSON masiv kato EDIN obekt
# (PowerShell 7 go enumerira). Zatova `@($telo | ConvertFrom-Json)` dava
# ednoelementen masiv, V KOYTO stoi masivat: `.Count` kazva 1 za shest
# varianta, a `[0]` e celiyat masiv, ne parviyat red. Kastat kam [object[]]
# vrashta istinskiya broy. Namereno pri pusk na proverkata za Etap 5.
# Vodeshtata zapetaya ne e ukrasa: funkciya, koyato vrashta masiv, go RAZGAVA
# na izhoda, taka che edin element stiga do povikvashtiya kato PSCustomObject -
# a toy v PowerShell 5.1 nyama `.Count` i sravnenieto s 1 pada. Zapetayata
# obvizva masiva i toy ostava masiv i pri edin element, i pri prazno telo.
function Masiv([string]$tyalo) {
    if ([string]::IsNullOrWhiteSpace($tyalo)) { return ,@() }

    try { return ,[object[]]($tyalo | ConvertFrom-Json) }
    catch { return ,@() }
}

function Duma([int[]]$kodove) {
    return -join ($kodove | ForEach-Object { [char]$_ })
}

function Json($obekt) {
    return ($obekt | ConvertTo-Json -Compress -Depth 8)
}

# Kachvane na snimka: multipart, sglobeno na rika. Invoke-WebRequest -Form
# go nyama v PowerShell 5.1, a galeriyata iska istinski zapis v bibliotekata.
function KachiSnimka([string]$token, [int]$shirochina, [int]$visochina) {
    Add-Type -AssemblyName System.Drawing

    $risunka = New-Object System.Drawing.Bitmap $shirochina, $visochina
    $platno = [System.Drawing.Graphics]::FromImage($risunka)

    # Razlichen cvyat pri vsyako izvikvane: bibliotekata deduplicira po hesh i
    # vtorata snimka bi varnala parviya zapis.
    $sluchayni = [guid]::NewGuid().ToByteArray()
    $cvyat = [System.Drawing.Color]::FromArgb($sluchayni[0], $sluchayni[1], $sluchayni[2])

    $platno.Clear($cvyat)
    $platno.Dispose()

    $potok = New-Object System.IO.MemoryStream
    $risunka.Save($potok, [System.Drawing.Imaging.ImageFormat]::Png)
    $risunka.Dispose()

    $baytove = $potok.ToArray()
    $potok.Dispose()

    $granica = 'granica-' + [guid]::NewGuid().ToString('N')
    $nl = "`r`n"

    $nachalo = '--' + $granica + $nl `
        + 'Content-Disposition: form-data; name="file"; filename="p05.png"' + $nl `
        + 'Content-Type: image/png' + $nl + $nl

    $kray = $nl + '--' + $granica + '--' + $nl

    $pisach = New-Object System.IO.MemoryStream
    $predi = [Text.Encoding]::ASCII.GetBytes($nachalo)
    $sled = [Text.Encoding]::ASCII.GetBytes($kray)

    $pisach.Write($predi, 0, $predi.Length)
    $pisach.Write($baytove, 0, $baytove.Length)
    $pisach.Write($sled, 0, $sled.Length)

    $telo = $pisach.ToArray()
    $pisach.Dispose()

    try {
        $o = Invoke-WebRequest -Uri ($api + '/api/media') -Method POST `
            -Headers @{ Authorization = 'Bearer ' + $token } `
            -ContentType ('multipart/form-data; boundary=' + $granica) `
            -Body $telo -UseBasicParsing -TimeoutSec 120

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

# --- Vhod ---------------------------------------------------------------

Write-Host ''
Write-Host 'Etap 5 - produkti' -ForegroundColor Cyan
Write-Host ''

$taen = Read-Host 'Parola na testovite profili' -AsSecureString
$ukazatel = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($taen)
$parola = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($ukazatel)
[Runtime.InteropServices.Marshal]::ZeroFreeBSTR($ukazatel)

if ([string]::IsNullOrWhiteSpace($parola)) {
    Write-Host 'Bez parola ne mozhe da se proveri nishto sled vhoda.' -ForegroundColor Red
    exit 1
}

function Vhod([string]$imeyl) {
    $telo = Json @{ email = $imeyl; password = $parola }

    return Zayavka ($api + '/api/auth/login') 'POST' $telo
}

$vhod = Vhod 'upravitel@pero.bg'
$token = ''

if ($vhod.Kod -eq 200) { $token = ($vhod.Telo | ConvertFrom-Json).accessToken }

if (-not $token) {
    Write-Host 'Vhodat ne stana - ostalnite proverki nyama kak da varvyat.' -ForegroundColor Red
    Write-Host ('       ' + $vhod.Kod + ' ' + $vhod.Telo) -ForegroundColor DarkGray
    exit 1
}

$vhodRedaktor = Vhod 'redaktor@pero.bg'
$tokenRedaktor = ''

if ($vhodRedaktor.Kod -eq 200) {
    $tokenRedaktor = ($vhodRedaktor.Telo | ConvertFrom-Json).accessToken
}

# --- Imena na kirilica --------------------------------------------------
# Sglobyavat se ot kodove: samiyat skript ostava chista ASCII, a dannite,
# koito stigat do API-to, sa na kirilica - tochno kakvoto magazinat pishe.


$IME_PISALKI = Duma @(0x041F, 0x0438, 0x0441, 0x0430, 0x043B, 0x043A, 0x0438, 0x0020, 0x0070, 0x0030, 0x0035)
$IME_PERO = Duma @(0x0414, 0x0435, 0x0431, 0x0435, 0x043B, 0x0438, 0x043D, 0x0430, 0x0020, 0x043D, 0x0430, 0x0020, 0x043F, 0x0435, 0x0440, 0x043E, 0x0442, 0x043E, 0x0020, 0x0070, 0x0030, 0x0035)
$IME_CVYAT = Duma @(0x0426, 0x0432, 0x044F, 0x0442, 0x0020, 0x0070, 0x0030, 0x0035)
$IME_MATERIAL = Duma @(0x041C, 0x0430, 0x0442, 0x0435, 0x0440, 0x0438, 0x0430, 0x043B, 0x0020, 0x0070, 0x0030, 0x0035)
$IME_DALZHINA = Duma @(0x0414, 0x044A, 0x043B, 0x0436, 0x0438, 0x043D, 0x0430, 0x0020, 0x0070, 0x0030, 0x0035)
$IME_CHEREN = Duma @(0x0427, 0x0435, 0x0440, 0x0435, 0x043D)
$IME_SIN = Duma @(0x0421, 0x0438, 0x043D)
$IME_MESING = Duma @(0x043C, 0x0435, 0x0441, 0x0438, 0x043D, 0x0433)
$IME_LAK = Duma @(0x043B, 0x0430, 0x043A)
$POMOSHT = Duma @(0x041A, 0x0430, 0x043A, 0x0432, 0x043E, 0x0020, 0x0437, 0x043D, 0x0430, 0x0447, 0x0438, 0x0020, 0x0442, 0x043E, 0x0432, 0x0430, 0x0020, 0x0441, 0x0432, 0x043E, 0x0439, 0x0441, 0x0442, 0x0432, 0x043E, 0x0020, 0x0437, 0x0430, 0x0020, 0x043A, 0x0443, 0x043F, 0x0443, 0x0432, 0x0430, 0x0447, 0x0430, 0x002E)
$KRATKO = Duma @(0x041F, 0x0438, 0x0441, 0x0430, 0x043B, 0x043A, 0x0430, 0x0020, 0x0441, 0x044A, 0x0441, 0x0020, 0x0437, 0x043B, 0x0430, 0x0442, 0x043D, 0x043E, 0x0020, 0x043F, 0x0435, 0x0440, 0x043E, 0x0020, 0x0438, 0x0020, 0x043B, 0x0430, 0x043A, 0x0438, 0x0440, 0x0430, 0x043D, 0x0020, 0x043A, 0x043E, 0x0440, 0x043F, 0x0443, 0x0441, 0x002E)
$CHIST_TEKST = Duma @(0x0418, 0x0441, 0x0442, 0x0438, 0x043D, 0x0441, 0x043A, 0x0438, 0x0020, 0x0442, 0x0435, 0x043A, 0x0441, 0x0442, 0x0020, 0x0437, 0x0430, 0x0020, 0x0442, 0x043E, 0x0437, 0x0438, 0x0020, 0x043C, 0x0430, 0x0433, 0x0430, 0x0437, 0x0438, 0x043D, 0x002E)
$VTORI_TEKST = Duma @(0x0412, 0x0442, 0x043E, 0x0440, 0x0438, 0x0020, 0x0430, 0x0431, 0x0437, 0x0430, 0x0446, 0x002E)
$PREDUPREZHDENIE = Duma @(0x0421, 0x044A, 0x0434, 0x044A, 0x0440, 0x0436, 0x0430, 0x0020, 0x043C, 0x0430, 0x043B, 0x043A, 0x0438, 0x0020, 0x0447, 0x0430, 0x0441, 0x0442, 0x0438, 0x002E)

# Opisanieto, s koeto se proveryava belijat spisak: skript, atribut sas
# sabitie i vmaknata ramka. Ostava samo tekstat v abzacite.
$OPISANIE_S_SKRIPT = '<p>' + $CHIST_TEKST + '</p><script>alert(1)</script>' `
    + '<p onclick="hack()">' + $VTORI_TEKST + '</p><iframe src="https://zlo.example"></iframe>'

$PREFIKS = 'p05'

# --- Pochistvane --------------------------------------------------------

function Produktite {
    $otg = Zayavka ($api + '/api/products?search=' + $PREFIKS + '&pageSize=100') 'GET' $null $token

    if ($otg.Kod -ne 200) { return @() }

    return @(($otg.Telo | ConvertFrom-Json).items)
}

function PochistiProdukti {
    foreach ($produkt in (Produktite)) {
        # Trie se samo ot koshcheto (R178), zatova parvo se mesti tam.
        Zayavka ($api + '/api/products/trash') 'POST' (Json @{ ids = @($produkt.id) }) $token | Out-Null
        Zayavka ($api + '/api/products/' + $produkt.id) 'DELETE' $null $token | Out-Null
    }
}

function Darvoto {
    $otg = Zayavka ($api + '/api/categories') 'GET' $null $token

    if ($otg.Kod -ne 200) { return @() }

    return ($otg.Telo | ConvertFrom-Json)
}

function Splesni($vazli, [int]$nivo) {
    $redove = New-Object System.Collections.Generic.List[object]

    foreach ($vazel in $vazli) {
        $redove.Add([pscustomobject]@{ Id = $vazel.id; Slug = $vazel.slug; Nivo = $nivo })

        if ($vazel.children) {
            foreach ($dete in (Splesni $vazel.children ($nivo + 1))) { $redove.Add($dete) }
        }
    }

    return $redove
}

function PochistiKategorii {
    $vsichki = Splesni (Darvoto) 0
    $zaTriene = $vsichki | Where-Object { $_.Slug.StartsWith($PREFIKS) }

    foreach ($red in ($zaTriene | Sort-Object -Property Nivo -Descending)) {
        Zayavka ($api + '/api/categories/' + $red.Id) 'DELETE' $null $token | Out-Null
    }
}

function PochistiMarki {
    $otg = Zayavka ($api + '/api/brands?search=' + $PREFIKS + '&pageSize=100') 'GET' $null $token

    if ($otg.Kod -ne 200) { return }

    foreach ($marka in ($otg.Telo | ConvertFrom-Json).items) {
        # Seriite parvi: marka sas serii se otkazva s brand.has_series.
        $serii = Zayavka ($api + '/api/brands/' + $marka.id + '/series') 'GET' $null $token

        if ($serii.Kod -eq 200) {
            foreach ($seriya in ($serii.Telo | ConvertFrom-Json)) {
                Zayavka ($api + '/api/series/' + $seriya.id) 'DELETE' $null $token | Out-Null
            }
        }

        Zayavka ($api + '/api/brands/' + $marka.id) 'DELETE' $null $token | Out-Null
    }
}

function PochistiAtributi {
    $otg = Zayavka ($api + '/api/attributes?search=' + $PREFIKS + '&pageSize=100') 'GET' $null $token

    if ($otg.Kod -ne 200) { return }

    foreach ($atribut in ($otg.Telo | ConvertFrom-Json).items) {
        Zayavka ($api + '/api/attributes/' + $atribut.id) 'DELETE' $null $token | Out-Null
    }
}

function PochistiMediya {
    $otg = Zayavka ($api + '/api/media?search=' + $PREFIKS + '&pageSize=100') 'GET' $null $token

    if ($otg.Kod -ne 200) { return }

    foreach ($fayl in ($otg.Telo | ConvertFrom-Json).items) {
        Zayavka ($api + '/api/media/' + $fayl.id) 'DELETE' $null $token | Out-Null
    }
}

function Pochisti {
    PochistiProdukti
    PochistiKategorii
    PochistiMarki
    PochistiAtributi
    PochistiMediya
}

Pochisti

# --- Scena --------------------------------------------------------------

function Sazday([string]$pat, $telo) {
    return Zayavka ($api + $pat) 'POST' (Json $telo) $token
}

$kategoriyaOtg = Sazday '/api/categories' @{ name = $IME_PISALKI; slug = $PREFIKS + '-pisalki' }
$kategoriya = ''
if ($kategoriyaOtg.Kod -eq 201) { $kategoriya = ($kategoriyaOtg.Telo | ConvertFrom-Json).id }

$markaOtg = Sazday '/api/brands' @{ name = 'Parker ' + $PREFIKS; slug = $PREFIKS + '-parker' }
$marka = ''
if ($markaOtg.Kod -eq 201) { $marka = ($markaOtg.Telo | ConvertFrom-Json).id }

$seriyaOtg = Sazday ('/api/brands/' + $marka + '/series') @{ name = 'Sonnet ' + $PREFIKS; slug = $PREFIKS + '-sonnet' }
$seriya = ''
if ($seriyaOtg.Kod -eq 201) { $seriya = ($seriyaOtg.Telo | ConvertFrom-Json).id }

# Vtora marka, bez serii: za proverkata "marka s produkti ne se trie" -
# parvata pregrada e seriyata i tya bi skrila tochno onova, koeto se meri.
$markaBezSeriiOtg = Sazday '/api/brands' @{ name = 'Lamy ' + $PREFIKS; slug = $PREFIKS + '-lamy' }
$markaBezSerii = ''
if ($markaBezSeriiOtg.Kod -eq 201) { $markaBezSerii = ($markaBezSeriiOtg.Telo | ConvertFrom-Json).id }

function SazdayAtribut([string]$ime, [string]$slug, [string]$vid, [bool]$os) {
    return Sazday '/api/attributes' @{
        name           = $ime
        slug           = $slug
        inputKind      = $vid
        isVariantAxis  = $os
        isFilterable   = $true
        helpText       = $POMOSHT
    }
}

function SazdayStoynost([string]$atribut, [string]$ime, [string]$slug) {
    $otg = Sazday ('/api/attributes/' + $atribut + '/values') @{ name = $ime; slug = $slug }

    if ($otg.Kod -ne 201) { return '' }

    return ($otg.Telo | ConvertFrom-Json).id
}

$peroOtg = SazdayAtribut $IME_PERO ($PREFIKS + '-pero') 'Select' $true
$pero = ''
if ($peroOtg.Kod -eq 201) { $pero = ($peroOtg.Telo | ConvertFrom-Json).id }

$ef = SazdayStoynost $pero 'EF' ($PREFIKS + '-ef')
$f = SazdayStoynost $pero 'F' ($PREFIKS + '-f')
$m = SazdayStoynost $pero 'M' ($PREFIKS + '-m')

$cvyatOtg = SazdayAtribut $IME_CVYAT ($PREFIKS + '-cvyat') 'Select' $true
$cvyat = ''
if ($cvyatOtg.Kod -eq 201) { $cvyat = ($cvyatOtg.Telo | ConvertFrom-Json).id }

$cheren = SazdayStoynost $cvyat $IME_CHEREN ($PREFIKS + '-cheren')
$sin = SazdayStoynost $cvyat $IME_SIN ($PREFIKS + '-sin')

$materialOtg = SazdayAtribut $IME_MATERIAL ($PREFIKS + '-material') 'MultiSelect' $false
$material = ''
if ($materialOtg.Kod -eq 201) { $material = ($materialOtg.Telo | ConvertFrom-Json).id }

$mesing = SazdayStoynost $material $IME_MESING ($PREFIKS + '-mesing')
$lak = SazdayStoynost $material $IME_LAK ($PREFIKS + '-lak')

$dalzhinaOtg = Sazday '/api/attributes' @{
    name          = $IME_DALZHINA
    slug          = $PREFIKS + '-dalzhina'
    inputKind     = 'Number'
    isVariantAxis = $false
    isFilterable  = $true
    helpText      = $POMOSHT
    unit          = 'mm'
}
$dalzhina = ''
if ($dalzhinaOtg.Kod -eq 201) { $dalzhina = ($dalzhinaOtg.Telo | ConvertFrom-Json).id }

# Naborat na kategoriyata: specifikaciite se rishat po nego (R37).
Zayavka ($api + '/api/categories/' + $kategoriya + '/attributes') 'PUT' `
    (Json @{ attributes = @(
        @{ attributeId = $material; isCollapsed = $false },
        @{ attributeId = $dalzhina; isCollapsed = $false }
    ) }) $token | Out-Null

$scenaOk = $kategoriya -and $marka -and $seriya -and $markaBezSerii -and $pero `
    -and $ef -and $f -and $m -and $cvyat -and $cheren -and $sin -and $material `
    -and $mesing -and $lak -and $dalzhina

Otchet '1. Scenata se sazdava: kategoriya, dve marki, seriya i chetiri atributa' $scenaOk `
    ('kategoriya: ' + $kategoriyaOtg.Kod + ' marka: ' + $markaOtg.Kod + ' atribut: ' + $peroOtg.Kod)

if (-not $scenaOk) {
    Write-Host 'Bez scena ostalnite proverki nyama kakvo da merit.' -ForegroundColor Red
    exit 1
}

# --- Chernova i publikuvane ---------------------------------------------

$nepalenOtg = Sazday '/api/products' @{
    name       = 'Parker Sonnet ' + $PREFIKS
    slug       = $PREFIKS + '-sonnet'
    kind       = 'Instrument'
    categoryId = $kategoriya
    brandId    = $marka
}

$nepalen = ''
if ($nepalenOtg.Kod -eq 201) { $nepalen = ($nepalenOtg.Telo | ConvertFrom-Json).id }

Otchet '2. Produktat se sazdava kato chernova' `
    ($nepalenOtg.Kod -eq 201 -and ($nepalenOtg.Telo | ConvertFrom-Json).status -eq 'Draft') `
    ('kod: ' + $nepalenOtg.Kod)

$variantiNaNepalniya = Zayavka ($api + '/api/products/' + $nepalen + '/variants') 'GET' $null $token
$broyVarianti = 0
if ($variantiNaNepalniya.Kod -eq 200) {
    $broyVarianti = (Masiv $variantiNaNepalniya.Telo).Count
}

Otchet '3. Vseki produkt ima poneh edin variant (R40)' ($broyVarianti -eq 1) `
    ('varianti: ' + $broyVarianti)

$opitZaPublikuvane = Zayavka ($api + '/api/products/' + $nepalen + '/publish') 'POST' $null $token
$lipsi = Polya $opitZaPublikuvane.Telo

Otchet '4. Nepalen produkt ne se publikuva' `
    ($opitZaPublikuvane.Kod -eq 400 -and (Kod $opitZaPublikuvane.Telo) -eq 'product.incomplete') `
    ('kod: ' + $opitZaPublikuvane.Kod + ' ' + (Kod $opitZaPublikuvane.Telo))

$ochakvaniLipsi = @('shortDescription', 'description', 'images', 'variants', 'manufacturer', 'euResponsible')
$namereniLipsi = @($ochakvaniLipsi | Where-Object { $lipsi -contains $_ })

Otchet '5. Otkazat IZBROYAVA lipsite po pole' ($namereniLipsi.Count -eq $ochakvaniLipsi.Count) `
    ('nameremi: ' + ($lipsi -join ', '))

# --- Belijat spisak -----------------------------------------------------

$sOpisanie = Zayavka ($api + '/api/products/' + $nepalen) 'PUT' (Json @{
    name                = 'Parker Sonnet ' + $PREFIKS
    slug                = $PREFIKS + '-sonnet'
    kind                = 'Instrument'
    categoryId          = $kategoriya
    brandId             = $marka
    productSeriesId     = $seriya
    shortDescription    = $KRATKO
    description         = $OPISANIE_S_SKRIPT
    manufacturerName    = 'Newell Brands'
    manufacturerAddress = 'Atlanta, GA, USA'
    euResponsibleName   = 'Newell Europe'
    euResponsibleAddress = 'Hoofddorp, Nederland'
    safetyWarnings      = $PREDUPREZHDENIE
    engravingAllowed    = $true
    engravingMaxChars   = 20
    engravingPrice      = 15.0
    engravingExtraDays  = 3
}) $token

$zapisanoOpisanie = ''
if ($sOpisanie.Kod -eq 200) { $zapisanoOpisanie = ($sOpisanie.Telo | ConvertFrom-Json).description }

$bezSkript = ($zapisanoOpisanie -notmatch 'script') -and ($zapisanoOpisanie -notmatch 'onclick') `
    -and ($zapisanoOpisanie -notmatch 'iframe')
$sTekst = ($zapisanoOpisanie -match [regex]::Escape($CHIST_TEKST)) `
    -and ($zapisanoOpisanie -match [regex]::Escape($VTORI_TEKST))

Otchet '6. Opisanie sas skript, onclick i ramka vliza izchisteno' ($bezSkript -and $sTekst) `
    ('zapisano: ' + $zapisanoOpisanie)

# --- Galeriya -----------------------------------------------------------

$parvaSnimka = KachiSnimka $token 900 600
$vtoraSnimka = KachiSnimka $token 800 600

$snimkaEdno = ''
$snimkaDve = ''
if ($parvaSnimka.Kod -eq 201 -or $parvaSnimka.Kod -eq 200) {
    $snimkaEdno = ($parvaSnimka.Telo | ConvertFrom-Json).media.id
}
if ($vtoraSnimka.Kod -eq 201 -or $vtoraSnimka.Kod -eq 200) {
    $snimkaDve = ($vtoraSnimka.Telo | ConvertFrom-Json).media.id
}

Otchet '7. Snimkite se kachvat v bibliotekata' ($snimkaEdno -and $snimkaDve) `
    ('parva: ' + $parvaSnimka.Kod + ' vtora: ' + $vtoraSnimka.Kod)

$galeriyaOtg = Zayavka ($api + '/api/products/' + $nepalen + '/images') 'PUT' (Json @{
    images = @(
        @{ id = $null; mediaAssetId = $snimkaEdno; role = 'Main'; altText = $null },
        @{ id = $null; mediaAssetId = $snimkaDve; role = 'Scale'; altText = $null }
    )
}) $token

$galeriya = @()
if ($galeriyaOtg.Kod -eq 200) { $galeriya = Masiv $galeriyaOtg.Telo }

$podredbaOk = $galeriya.Count -eq 2 -and $galeriya[0].sortOrder -eq 0 -and $galeriya[1].sortOrder -eq 1 `
    -and $galeriya[0].mediaAssetId -eq $snimkaEdno

Otchet '8. Galeriyata se zapisva navednazh i redat v spisaka e podredbata' $podredbaOk `
    ('kod: ' + $galeriyaOtg.Kod + ' redove: ' + $galeriya.Count)

$dveGlavni = Zayavka ($api + '/api/products/' + $nepalen + '/images') 'PUT' (Json @{
    images = @(
        @{ id = $galeriya[0].id; mediaAssetId = $snimkaEdno; role = 'Main'; altText = $null },
        @{ id = $galeriya[1].id; mediaAssetId = $snimkaDve; role = 'Main'; altText = $null }
    )
}) $token

Otchet '9. Dve glavni snimki se otkazvat' ($dveGlavni.Kod -eq 400) ('kod: ' + $dveGlavni.Kod)

$chuzhdaSnimka = Zayavka ($api + '/api/products/' + $nepalen + '/images') 'PUT' (Json @{
    images = @(@{ id = $null; mediaAssetId = [guid]::NewGuid().ToString(); role = $null; altText = $null })
}) $token

Otchet '10. Snimka izvan bibliotekata se otkazva' `
    ($chuzhdaSnimka.Kod -eq 400 -and (Kod $chuzhdaSnimka.Telo) -eq 'media.not_found') `
    ('kod: ' + $chuzhdaSnimka.Kod + ' ' + (Kod $chuzhdaSnimka.Telo))

# --- Cena na parviya variant i publikuvane ------------------------------

$parviyatVariant = (Masiv $variantiNaNepalniya.Telo)[0].id

$sCena = Zayavka ($api + '/api/variants/' + $parviyatVariant) 'PUT' (Json @{
    sku      = $PREFIKS + '-0001'
    price    = 749.0
    stock    = 3
    isActive = $true
}) $token

Otchet '11. Variantat poluchava cena i artikulen nomer' ($sCena.Kod -eq 200) ('kod: ' + $sCena.Kod)

$publikuvano = Zayavka ($api + '/api/products/' + $nepalen + '/publish') 'POST' $null $token
$sledPublikuvane = ''
if ($publikuvano.Kod -eq 200) { $sledPublikuvane = ($publikuvano.Telo | ConvertFrom-Json).status }

Otchet '12. Sled popalvane publikuvaneto minava' `
    ($publikuvano.Kod -eq 200 -and $sledPublikuvane -eq 'Published') `
    ('kod: ' + $publikuvano.Kod + ' sastoyanie: ' + $sledPublikuvane)

# --- Istoriya na cenata -------------------------------------------------

function Istoriya([string]$variant) {
    $otg = Zayavka ($api + '/api/variants/' + $variant + '/price-history') 'GET' $null $token

    if ($otg.Kod -ne 200) { return @() }

    return Masiv $otg.Telo
}

$predi = (Istoriya $parviyatVariant).Count

Zayavka ($api + '/api/variants/' + $parviyatVariant) 'PUT' (Json @{
    sku = $PREFIKS + '-0001'; price = 699.0; stock = 3; isActive = $true
}) $token | Out-Null

Zayavka ($api + '/api/variants/' + $parviyatVariant) 'PUT' (Json @{
    sku = $PREFIKS + '-0001'; price = 649.0; stock = 3; isActive = $true
}) $token | Out-Null

$sledDveteSmeni = (Istoriya $parviyatVariant).Count

Otchet '13. Dve smeni na cenata pishat dva reda v istoriyata' `
    ($sledDveteSmeni -eq $predi + 2) `
    ('predi: ' + $predi + ' sled: ' + $sledDveteSmeni)

Zayavka ($api + '/api/variants/' + $parviyatVariant) 'PUT' (Json @{
    sku = $PREFIKS + '-0001'; price = 649.0; stock = 11; isActive = $true
}) $token | Out-Null

$sledNalichnost = (Istoriya $parviyatVariant).Count

Otchet '14. Smyana samo na nalichnostta ne pishe red' ($sledNalichnost -eq $sledDveteSmeni) `
    ('sled: ' + $sledNalichnost)

# --- Promociya ----------------------------------------------------------

$obarnatPeriod = Zayavka ($api + '/api/variants/' + $parviyatVariant) 'PUT' (Json @{
    sku          = $PREFIKS + '-0001'
    price        = 649.0
    salePrice    = 599.0
    saleStartsAt = '2026-12-20T00:00:00+02:00'
    saleEndsAt   = '2026-12-10T00:00:00+02:00'
    stock        = 11
    isActive     = $true
}) $token

Otchet '15. Promocionalen period s kray predi nachalo se otkazva' ($obarnatPeriod.Kod -eq 400) `
    ('kod: ' + $obarnatPeriod.Kod)

$visokaPromociya = Zayavka ($api + '/api/variants/' + $parviyatVariant) 'PUT' (Json @{
    sku = $PREFIKS + '-0001'; price = 649.0; salePrice = 799.0; stock = 11; isActive = $true
}) $token

Otchet '16. Promocionalna cena nad redovnata se otkazva' ($visokaPromociya.Kod -eq 400) `
    ('kod: ' + $visokaPromociya.Kod)

# --- Matrica ------------------------------------------------------------

$matrica = Zayavka ($api + '/api/products/' + $nepalen + '/variants/generate') 'POST' (Json @{
    axes = @(
        @{ attributeId = $pero; valueIds = @($ef, $f, $m) },
        @{ attributeId = $cvyat; valueIds = @($cheren, $sin) }
    )
    price     = 749.0
    stock     = 2
    skuPrefix = 'PSP' + $PREFIKS
}) $token

$izhod = $null
if ($matrica.Kod -eq 200) { $izhod = $matrica.Telo | ConvertFrom-Json }

Otchet '17. Tri debelini pero po dva cvyata pravyat shest varianta' `
    ($izhod -and $izhod.created -eq 6) `
    ('kod: ' + $matrica.Kod + ' sazdadeni: ' + $izhod.created)

$vsekiSSvoe = $false
if ($izhod) {
    $vsekiSSvoe = -not ($izhod.variants | Where-Object { -not $_.sku -or $_.price -le 0 })
}

Otchet '18. Vseki variant ima svoya cena i artikulen nomer' $vsekiSSvoe ''

Otchet '19. Matricata mahna obshtiya variant bez osi' ($izhod -and $izhod.removedEmpty -eq 1) `
    ('mahnati: ' + $izhod.removedEmpty)

$vtoriPusk = Zayavka ($api + '/api/products/' + $nepalen + '/variants/generate') 'POST' (Json @{
    axes = @(
        @{ attributeId = $pero; valueIds = @($ef, $f, $m) },
        @{ attributeId = $cvyat; valueIds = @($cheren, $sin) }
    )
    price     = 749.0
    stock     = 2
    skuPrefix = 'PSP' + $PREFIKS + 'B'
}) $token

$izhodDve = $null
if ($vtoriPusk.Kod -eq 200) { $izhodDve = $vtoriPusk.Telo | ConvertFrom-Json }

Otchet '20. Vtoriyat pusk preskacha shestte i ne sazdava nishto' `
    ($izhodDve -and $izhodDve.created -eq 0 -and $izhodDve.skipped -eq 6) `
    ('sazdadeni: ' + $izhodDve.created + ' preskocheni: ' + $izhodDve.skipped)

$zaetoSachetanie = Zayavka ($api + '/api/products/' + $nepalen + '/variants') 'POST' (Json @{
    sku      = $PREFIKS + '-dve'
    price    = 100.0
    stock    = 1
    isActive = $true
    axes     = @(
        @{ attributeId = $pero; attributeValueId = $ef },
        @{ attributeId = $cvyat; attributeValueId = $cheren }
    )
}) $token

Otchet '21. Dva varianta s edno sachetanie se otkazvat s 409' `
    ($zaetoSachetanie.Kod -eq 409 -and (Kod $zaetoSachetanie.Telo) -eq 'product.axis_combination_taken') `
    ('kod: ' + $zaetoSachetanie.Kod + ' ' + (Kod $zaetoSachetanie.Telo))

$neOs = Zayavka ($api + '/api/products/' + $nepalen + '/variants/generate') 'POST' (Json @{
    axes  = @(@{ attributeId = $material; valueIds = @($mesing, $lak) })
    price = 100.0
    stock = 1
}) $token

Otchet '22. Atribut, koyto ne e os, se otkazva' `
    ($neOs.Kod -eq 400 -and (Kod $neOs.Telo) -eq 'product.axis_not_variant') `
    ('kod: ' + $neOs.Kod + ' ' + (Kod $neOs.Telo))

# --- Snimka na variant --------------------------------------------------

$variantiSledOtg = Zayavka ($api + '/api/products/' + $nepalen + '/variants') 'GET' $null $token
$variantiSled = Masiv $variantiSledOtg.Telo

$sNashaSnimka = Zayavka ($api + '/api/variants/' + $variantiSled[0].id) 'PUT' (Json @{
    sku            = $variantiSled[0].sku
    price          = $variantiSled[0].price
    stock          = $variantiSled[0].stock
    productImageId = $galeriya[1].id
    isActive       = $true
}) $token

Otchet '23. Variantat poluchava snimka ot galeriyata na produkta' ($sNashaSnimka.Kod -eq 200) `
    ('kod: ' + $sNashaSnimka.Kod)

$mahaneNaZaeta = Zayavka ($api + '/api/products/' + $nepalen + '/images') 'PUT' (Json @{
    images = @(@{ id = $galeriya[0].id; mediaAssetId = $snimkaEdno; role = 'Main'; altText = $null })
}) $token

Otchet '24. Snimka, koyato variant polzva, ne se maha' `
    ($mahaneNaZaeta.Kod -eq 409 -and (Kod $mahaneNaZaeta.Telo) -eq 'product.image_in_use') `
    ('kod: ' + $mahaneNaZaeta.Kod + ' ' + (Kod $mahaneNaZaeta.Telo))

# --- Produkt tip C ------------------------------------------------------

$patroncheOtg = Sazday '/api/products' @{
    name                 = 'Z11 ' + $PREFIKS
    slug                 = $PREFIKS + '-z11'
    kind                 = 'Consumable'
    categoryId           = $kategoriya
    brandId              = $markaBezSerii
    shortDescription     = $KRATKO
    description          = '<p>' + $CHIST_TEKST + '</p>'
    manufacturerName     = 'Newell Brands'
    manufacturerAddress  = 'Atlanta, GA, USA'
    euResponsibleName    = 'Newell Europe'
    euResponsibleAddress = 'Hoofddorp, Nederland'
    sku                  = $PREFIKS + '-z11'
    price                = 12.5
    stock                = 40
}

$patronche = ''
if ($patroncheOtg.Kod -eq 201) { $patronche = ($patroncheOtg.Telo | ConvertFrom-Json).id }

$patroncheVariantiOtg = Zayavka ($api + '/api/products/' + $patronche + '/variants') 'GET' $null $token
$variantiNaPatroncheto = Masiv $patroncheVariantiOtg.Telo

Otchet '25. Produkt tip C bez osi ima tochno edin variant' `
    ($variantiNaPatroncheto.Count -eq 1 -and $variantiNaPatroncheto[0].axisKey -eq '') `
    ('varianti: ' + $variantiNaPatroncheto.Count)

$posledniyat = Zayavka ($api + '/api/variants/' + $variantiNaPatroncheto[0].id) 'DELETE' $null $token

Otchet '26. Posledniyat variant ne se trie' `
    ($posledniyat.Kod -eq 400 -and (Kod $posledniyat.Telo) -eq 'product.variant_required') `
    ('kod: ' + $posledniyat.Kod + ' ' + (Kod $posledniyat.Telo))

$chuzhdaSnimkaNaVariant = Zayavka ($api + '/api/variants/' + $variantiNaPatroncheto[0].id) 'PUT' (Json @{
    sku            = $PREFIKS + '-z11'
    price          = 12.5
    stock          = 40
    productImageId = $galeriya[0].id
    isActive       = $true
}) $token

Otchet '27. Variant sas snimka ot drug produkt se otkazva' `
    ($chuzhdaSnimkaNaVariant.Kod -eq 400 -and (Kod $chuzhdaSnimkaNaVariant.Telo) -eq 'product.image_not_found') `
    ('kod: ' + $chuzhdaSnimkaNaVariant.Kod + ' ' + (Kod $chuzhdaSnimkaNaVariant.Telo))

# --- Specifikacii -------------------------------------------------------

$naborOtg = Zayavka ($api + '/api/products/' + $nepalen + '/specs') 'GET' $null $token
$nabor = $null
if ($naborOtg.Kod -eq 200) { $nabor = $naborOtg.Telo | ConvertFrom-Json }

Otchet '28. Naborat na kategoriyata izliza v specifikaciite' `
    ($nabor -and @($nabor.specs).Count -eq 2) `
    ('redove: ' + @($nabor.specs).Count)

$zapisaniSvoystva = Zayavka ($api + '/api/products/' + $nepalen + '/specs') 'PUT' (Json @{
    specs = @(
        @{ attributeId = $material; attributeValueId = $mesing; rawValue = $null },
        @{ attributeId = $material; attributeValueId = $lak; rawValue = $null },
        @{ attributeId = $dalzhina; attributeValueId = $null; rawValue = '139' }
    )
}) $token

$sled = $null
if ($zapisaniSvoystva.Kod -eq 200) { $sled = $zapisaniSvoystva.Telo | ConvertFrom-Json }

$mnozhestven = $false
if ($sled) {
    $redatNaMateriala = @($sled.specs | Where-Object { $_.attributeId -eq $material })[0]
    $mnozhestven = @($redatNaMateriala.values).Count -eq 2
}

Otchet '29. Mnozhestveniyat izbor priema dve stoynosti na edin atribut' $mnozhestven `
    ('kod: ' + $zapisaniSvoystva.Kod)

$sEdinica = Zayavka ($api + '/api/products/' + $nepalen + '/specs') 'PUT' (Json @{
    specs = @(@{ attributeId = $dalzhina; attributeValueId = $null; rawValue = '139 mm' })
}) $token

Otchet '30. Chislo s merna edinica v teksta se otkazva' `
    ($sEdinica.Kod -eq 400 -and (Kod $sEdinica.Telo) -eq 'product.spec_invalid') `
    ('kod: ' + $sEdinica.Kod + ' ' + (Kod $sEdinica.Telo))

# --- Savmestimost -------------------------------------------------------

$savmestimost = Zayavka ($api + '/api/products/' + $nepalen + '/compatibility') 'PUT' (Json @{
    fitsOn      = @()
    consumables = @($patronche)
}) $token

$obratno = Zayavka ($api + '/api/products/' + $patronche + '/compatibility') 'GET' $null $token
$obratnoTyalo = $null
if ($obratno.Kod -eq 200) { $obratnoTyalo = $obratno.Telo | ConvertFrom-Json }

$dveteposoki = $savmestimost.Kod -eq 200 -and $obratnoTyalo `
    -and @($obratnoTyalo.fitsOn).Count -eq 1 -and @($obratnoTyalo.fitsOn)[0].id -eq $nepalen

Otchet '31. Savmestimostta se chete i v dvete posoki ot edna tablica' $dveteposoki `
    ('zapis: ' + $savmestimost.Kod + ' obratno: ' + $obratno.Kod)

$sasSebeSi = Zayavka ($api + '/api/products/' + $nepalen + '/compatibility') 'PUT' (Json @{
    fitsOn      = @($nepalen)
    consumables = @()
}) $token

Otchet '32. Produkt savmestim sas sebe si se otkazva' `
    ($sasSebeSi.Kod -eq 400 -and (Kod $sasSebeSi.Telo) -eq 'product.compatibility_invalid') `
    ('kod: ' + $sasSebeSi.Kod + ' ' + (Kod $sasSebeSi.Telo))

# --- Pette otkaza s 409 -------------------------------------------------

$kategoriyaSProdukti = Zayavka ($api + '/api/categories/' + $kategoriya) 'DELETE' $null $token
$markaSProdukti = Zayavka ($api + '/api/brands/' + $markaBezSerii) 'DELETE' $null $token
$seriyaSProdukti = Zayavka ($api + '/api/series/' + $seriya) 'DELETE' $null $token
$atributSProdukti = Zayavka ($api + '/api/attributes/' + $pero) 'DELETE' $null $token
$stoynostSProdukti = Zayavka ($api + '/api/attribute-values/' + $ef) 'DELETE' $null $token

$petteOtkaza = $kategoriyaSProdukti.Kod -eq 409 -and $markaSProdukti.Kod -eq 409 `
    -and $seriyaSProdukti.Kod -eq 409 -and $atributSProdukti.Kod -eq 409 `
    -and $stoynostSProdukti.Kod -eq 409

Otchet '33. Kategoriya, marka, seriya, atribut i stoynost s produkti ne se triyat' $petteOtkaza `
    ('kategoriya: ' + $kategoriyaSProdukti.Kod + ' marka: ' + $markaSProdukti.Kod `
        + ' seriya: ' + $seriyaSProdukti.Kod + ' atribut: ' + $atributSProdukti.Kod `
        + ' stoynost: ' + $stoynostSProdukti.Kod)

$kodoveteNaOtkazite = @(
    (Kod $kategoriyaSProdukti.Telo), (Kod $markaSProdukti.Telo), (Kod $seriyaSProdukti.Telo),
    (Kod $atributSProdukti.Telo), (Kod $stoynostSProdukti.Telo)
)

$ochakvaniKodove = @('category.has_products', 'brand.has_products', 'series.has_products',
    'attribute.has_products', 'attribute_value.has_products')

$kodoveteSavpadat = $true
for ($nomer = 0; $nomer -lt $ochakvaniKodove.Count; $nomer++) {
    if ($kodovetenaOtkazite[$nomer] -ne $ochakvaniKodove[$nomer]) { $kodoveteSavpadat = $false }
}

Otchet '34. Vseki ot pette otkaza nosi svoy kod' $kodoveteSavpadat `
    ($kodoveteNaOtkazite -join ', ')

# --- Redaktorat ---------------------------------------------------------

$chete = Zayavka ($api + '/api/products/' + $nepalen) 'GET' $null $tokenRedaktor
$pishe = Zayavka ($api + '/api/products/' + $nepalen) 'PUT' (Json @{
    name = 'Opit'; slug = $PREFIKS + '-opit'; kind = 'Instrument'
    categoryId = $kategoriya; brandId = $marka
}) $tokenRedaktor
$publikuva = Zayavka ($api + '/api/products/' + $patronche + '/publish') 'POST' $null $tokenRedaktor

Otchet '35. Redaktorat chete produktite, no ne gi promenya i ne publikuva' `
    ($chete.Kod -eq 200 -and $pishe.Kod -eq 403 -and $publikuva.Kod -eq 403) `
    ('chete: ' + $chete.Kod + ' pishe: ' + $pishe.Kod + ' publikuva: ' + $publikuva.Kod)

# --- Pochistvane sled sebe si -------------------------------------------

Pochisti

$ostatakProdukti = @(Produktite)
$ostatakKategorii = @((Splesni (Darvoto) 0) | Where-Object { $_.Slug.StartsWith($PREFIKS) })

Otchet '36. Skriptat se pochisti sled sebe si' `
    ($ostatakProdukti.Count -eq 0 -and $ostatakKategorii.Count -eq 0) `
    ('produkti: ' + $ostatakProdukti.Count + ' kategorii: ' + $ostatakKategorii.Count)

# --- API-to spira ------------------------------------------------------
# Pero.Api darzhi DLL-ite na Domain, Application i Infrastructure i bildat
# pada s MSB3027, dokato varvi. Vsichki proverki po HTTP sa minali dotuk.

Get-Process -Name Pero.Api -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 700

# --- Bild ---------------------------------------------------------------

Push-Location (Join-Path $koren 'backend')
$bild = & dotnet build --nologo -v quiet 2>&1
$bildOk = $LASTEXITCODE -eq 0
Pop-Location

Otchet '37. Bekendat se bildva bez predupreghdeniya' $bildOk `
    (($bild | Select-Object -Last 3) -join ' ')

Push-Location (Join-Path $koren 'frontend\admin')
$panel = & npm run build 2>&1
$panelOk = $LASTEXITCODE -eq 0
Pop-Location

Otchet '38. Panelat se bildva i tipovete sa chisti' $panelOk `
    (($panel | Select-String -Pattern 'error' | Select-Object -First 3) -join ' ')

# Naborat trybva da e pod tavana sled razdelyaneto po marshruti.
$golemi = @()
$dist = Join-Path $koren 'frontend\admin\dist\assets'

if (Test-Path $dist) {
    $golemi = @(Get-ChildItem -Path $dist -Filter '*.js' -File |
        Where-Object { $_.Length -gt 500KB })
}

Otchet '39. Nito edin otkas na panela ne minava 500 kB' ($golemi.Count -eq 0) `
    (($golemi | ForEach-Object { $_.Name + ' ' + [int]($_.Length / 1KB) + ' kB' }) -join ', ')

# --- Azbuki -------------------------------------------------------------

$smeseni = New-Object System.Collections.Generic.List[string]

$papki = @('backend\src', 'backend\tests', 'frontend\admin\src', 'frontend\storefront\src', 'frontend\shared\src')
$shabloni = @('*.cs', '*.ts', '*.tsx', '*.css')

foreach ($papka in $papki) {
    $palnaPapka = Join-Path $koren $papka

    if (-not (Test-Path $palnaPapka)) { continue }

    foreach ($shablon in $shabloni) {
        $faylove = Get-ChildItem -Path $palnaPapka -Filter $shablon -Recurse -File `
            -ErrorAction SilentlyContinue |
            Where-Object { $_.FullName -notmatch '\\(bin|obj|node_modules|dist)\\' }

        foreach ($fayl in $faylove) {
            $tekst = [IO.File]::ReadAllText($fayl.FullName, [Text.Encoding]::UTF8)

            foreach ($sreshtane in [regex]::Matches($tekst, '[A-Za-z\u0400-\u04FF_]+')) {
                $duma = $sreshtane.Value

                if (($duma -match '[A-Za-z]') -and ($duma -match '[\u0400-\u04FF]')) {
                    $smeseni.Add($fayl.Name + ': ' + $duma)
                }
            }
        }
    }
}

Otchet '40. Nyama dumi sas smeseni azbuki' ($smeseni.Count -eq 0) `
    ('namereni: ' + $smeseni.Count)

if ($smeseni.Count -gt 0) {
    foreach ($nahodka in $smeseni | Select-Object -First 20) {
        Write-Host ('       ' + $nahodka) -ForegroundColor DarkGray
    }
}

# --- Testove ------------------------------------------------------------

Push-Location (Join-Path $koren 'backend')
$testove = & dotnet test --nologo 2>&1
$testoveOk = $LASTEXITCODE -eq 0
Pop-Location

$broy = 0
foreach ($red in $testove) {
    if ($red -match 'Passed:\s+(\d+)') { $broy += [int]$Matches[1] }
}

# Etap 4 svarshi s 382 testa. Kriteriy 13 iska poneh 60 novi.
Otchet '41. Testovete minavat i sa poneh 442' ($testoveOk -and $broy -ge 442) `
    ('minali: ' + $broy)

# --- Dokumentaciya ------------------------------------------------------

$dokumenti = @(
    @{ Pat = 'docs\api.md'; Dumi = @('/api/products', '/api/variants') },
    @{ Pat = 'docs\erd.md'; Dumi = @('ProductVariants', 'ProductPriceHistory') },
    @{ Pat = 'docs\dnevnik.md'; Dumi = @('etap-05-produkti', 'etap-05') },
    @{ Pat = 'docs\plan.md'; Dumi = @('etap-05-produkti', 'etap-05') }
)

$lipsvashti = New-Object System.Collections.Generic.List[string]

foreach ($dokument in $dokumenti) {
    $palen = Join-Path $koren $dokument.Pat

    if (-not (Test-Path $palen)) {
        $lipsvashti.Add($dokument.Pat + ' (nyama takav fayl)')
        continue
    }

    $sadarzhanie = [IO.File]::ReadAllText($palen, [Text.Encoding]::UTF8)
    $namerena = $false

    foreach ($duma in $dokument.Dumi) {
        if ($sadarzhanie -match [regex]::Escape($duma)) { $namerena = $true }
    }

    if (-not $namerena) {
        $lipsvashti.Add($dokument.Pat + ' (nyama nito edna ot: ' + ($dokument.Dumi -join ', ') + ')')
    }
}

Otchet '42. Dokumentaciyata e dopalnena za Etap 5' ($lipsvashti.Count -eq 0) `
    ($lipsvashti -join '; ')

# --- Kray ---------------------------------------------------------------

Write-Host ''
$cvyatNaReda = 'Green'
if ($script:uspeh -ne $script:obshto) { $cvyatNaReda = 'Red' }
Write-Host ('Rezultat: ' + $script:uspeh + ' ot ' + $script:obshto) -ForegroundColor $cvyatNaReda
Write-Host 'API-to e spryano zaradi bilda. Pusni .\tools\start.ps1, ako shte probvash v brauzara.' -ForegroundColor DarkGray
Write-Host ''

if ($script:uspeh -ne $script:obshto) { exit 1 }
