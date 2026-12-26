# Proverka na Etap 7 - katalog: kategoriyna stranica, filtri i tarsene.
#
# Pusni API-to (tools\start.ps1 ili dotnet run) i izpalni:
#   .\tools\proverka-etap-07.ps1
#
# Skriptat iska parolata na testovite profili, zashtoto sazdava scenata si
# prez API-to: kategorii, marka, atributi, 52 produkta s varianti i snimka.
# Bez chovek pred ekrana parolata se podava i kato parametar:
#   .\tools\proverka-etap-07.ps1 -Parola '...'
#
# Vsichko, koeto sazdava, nosi `p07` v imeto ili v adresa, i se trie i PREDI,
# i SLED puska - inak vtoriyat pusk pada s "zaet adres".
#
# Kray na proverkite po HTTP skriptat SPIRA Pero.Api: inache bildat pada s
# MSB3027, zashtoto varvyashtiyat process darzhi DLL-ite.

# Parolata mozhe da doyde i kato parametar - taka skriptat varvi i bez chovek
# pred ekrana. Bez neya se pita na ekrana, s `-AsSecureString`.
param([string]$Parola = '')

[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

# NE se kazva `$koren`: po-dolu `$koren` e korenovata KATEGORIYA na scenata, i
# dvete imena se sblaskaha - proverkite po fayl tarseha `docs\api.md` pod id na
# kategoriya i otkazvaha s "nyama takav fayl". Edno ime, dve znacheniya.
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

function Zayavka {
    param(
        [string]$adres,
        [string]$metod = 'GET',
        [string]$telo = $null,
        [string]$token = $null,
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

    if ($telo) {
        # UTF-8 bayt po bayt. Inache PowerShell 5.1 prekodira niza sas
        # sistemnata kodova stranica i kirilicata stiga razvalena.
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

# Zasada 1 na PowerShell 5.1: `@($telo | ConvertFrom-Json)` varshta EDIN
# element za JSON masiv - konveyarat ne izbroyava masiva, a go podava kato
# edin obekt. Pravilno e [object[]].
function Masiv([string]$tyalo) {
    if (-not $tyalo) { return @() }
    try { return [object[]]($tyalo | ConvertFrom-Json) } catch { return @() }
}

function Obekt([string]$tyalo) {
    if (-not $tyalo) { return $null }
    try { return ($tyalo | ConvertFrom-Json) } catch { return $null }
}

# Pomoshtnik za HTML: parcheto mezhdu dva niza. Dostatachen e za tova, koeto
# se proveryava tuk - ima li gi elementite i v kakav red se poyavyavat.
function Mezhdu([string]$tekst, [string]$ot, [string]$do) {
    $a = $tekst.IndexOf($ot)
    if ($a -lt 0) { return '' }
    $a += $ot.Length
    $b = $tekst.IndexOf($do, $a)
    if ($b -lt 0) { return '' }
    return $tekst.Substring($a, $b - $a)
}

function Broy([string]$tekst, [string]$parche) {
    return [regex]::Matches($tekst, [regex]::Escape($parche)).Count
}

Write-Host ''
Write-Host 'Etap 7 - katalog: kategoriyna stranica, filtri i tarsene' -ForegroundColor Cyan
Write-Host ''

$parola = $Parola

if (-not $parola) {
    $taen = Read-Host 'Parola na testovite profili' -AsSecureString
    $ukazatel = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($taen)
    $parola = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($ukazatel)
    [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($ukazatel)
}

if ([string]::IsNullOrWhiteSpace($parola)) {
    Write-Host 'Bez parola ne mozhe da se sazdade scenata.' -ForegroundColor Red
    exit 1
}

function Token([string]$imeyl) {
    $vhod = Zayavka ($api + '/api/auth/login') 'POST' (Json @{ email = $imeyl; password = $parola })

    if ($vhod.Kod -eq 200) { return [string](Obekt $vhod.Telo).accessToken }

    return ''
}

$token = Token 'admin@pero.bg'

if (-not $token) {
    Write-Host 'Vhodat kato administrator ne stana.' -ForegroundColor Red
    exit 1
}

$PREFIKS = 'p07'

# --- Imena na kirilica --------------------------------------------------
# Sglobyavat se ot kodove: samiyat skript ostava chista ASCII, a dannite,
# koito stigat do API-to, sa na kirilica - tochno kakvoto magazinat pishe.
# Tezi dve imena nosyat i dve proverki: translateraciyata na adresa (R22) i
# sravnenieto na kirilica bez oglej na regista.

$IME_KOREN = Duma @(0x041F, 0x0438, 0x0441, 0x0430, 0x043B, 0x043A, 0x0438, 0x0020, 0x0070, 0x0030, 0x0037)
$IME_PRODUKT = Duma @(0x041F, 0x0438, 0x0441, 0x0430, 0x043B, 0x043A, 0x0430, 0x0020, 0x0070, 0x0030, 0x0037)
$IME_CVYAT = Duma @(0x0426, 0x0432, 0x044F, 0x0442, 0x0020, 0x0070, 0x0030, 0x0037)
$IME_CHEREN = Duma @(0x0427, 0x0435, 0x0440, 0x0435, 0x043D)
$IME_SIN = Duma @(0x0421, 0x0438, 0x043D)
$IME_ZELEN = Duma @(0x0417, 0x0435, 0x043B, 0x0435, 0x043D)
$IME_MATERIAL = Duma @(0x041C, 0x0430, 0x0442, 0x0435, 0x0440, 0x0438, 0x0430, 0x043B, 0x0020, 0x0070, 0x0030, 0x0037)
$IME_MESING = Duma @(0x041C, 0x0435, 0x0441, 0x0438, 0x043D, 0x0433)
$IME_SMOLA = Duma @(0x0421, 0x043C, 0x043E, 0x043B, 0x0430)
$POMOSHT = Duma @(0x041A, 0x0430, 0x043A, 0x0432, 0x043E, 0x0020, 0x0437, 0x043D, 0x0430, 0x0447, 0x0438, 0x002E)
$OPISANIE = Duma @(0x041F, 0x044A, 0x0440, 0x0432, 0x043E, 0x002E, 0x0020, 0x0412, 0x0442, 0x043E, 0x0440, 0x043E, 0x002E, 0x0020, 0x0422, 0x0440, 0x0435, 0x0442, 0x043E, 0x002E)

# --- Pochistvane --------------------------------------------------------
# Redat e obraten na zavisimostite: produktite parvi, inache kategoriyata,
# markata i atributite otkazvat s 409 - kakto tryabva.

function Spisak([string]$pat) {
    $o = Zayavka ($api + $pat) 'GET' $null $token

    if ($o.Kod -ne 200) { return @() }

    $razbrano = Obekt $o.Telo

    # Zasada 3 na PowerShell 5.1: `$obekt.items` varhu MASIV ne varshta null,
    # a parametriziranoto svoystvo `Item` na samiya masiv - toest istina.
    # Zatova se pita za SASHTESTVUVANETO na svoystvoto, i samo varhu obekt.
    if ($razbrano -is [array]) { return [object[]]$razbrano }
    if ($null -eq $razbrano) { return @() }
    if ($razbrano.PSObject.Properties['items']) { return [object[]]$razbrano.items }

    return @()
}

# Zasada 5 na PowerShell 5.1: `@($null)` NE e prazen masiv, a masiv s edin
# element - samiya null. Zatova listat se prezhda prez `$null -eq`, a ne prez
# `@(...)`: bez tazi proverka recursiyata slaga null za vsyako liste i
# sledvashtoto chetene pada s "Cannot index into a null array".
function RazganatoDarvo($koreni) {
    $vsichki = New-Object System.Collections.Generic.List[object]

    if ($null -eq $koreni) { return $vsichki }

    foreach ($vazel in @($koreni)) {
        if ($null -eq $vazel) { continue }

        $vsichki.Add($vazel)

        if ($vazel.PSObject.Properties['children']) {
            foreach ($dete in @(RazganatoDarvo $vazel.children)) { $vsichki.Add($dete) }
        }
    }

    return $vsichki
}

function Pochisti {
    # Tavanat na `pageSize` pri produktite e 200 (R172). Nad nego krainata
    # tochka otgovarya 400, `Spisak` varshta prazno i NISHTO ne se trie - a
    # sledvashtiyat pusk pada s "zaet adres" i s 409 za markata i kategoriyata.
    # Scenata e 55 produkta, zatova stranicite se obhozhdat v cikal.
    for ($krag = 0; $krag -lt 5; $krag++) {
        $redove = @(Spisak ('/api/products?search=' + $PREFIKS + '&pageSize=100'))

        if ($redove.Count -eq 0) { break }

        foreach ($red in $redove) {
            # Trie se samo ot koshcheto (R178), zatova parvo se mesti tam.
            Zayavka ($api + '/api/products/trash') 'POST' (Json @{ ids = @($red.id) }) $token | Out-Null
            Zayavka ($api + '/api/products/' + $red.id) 'DELETE' $null $token | Out-Null
        }
    }

    foreach ($red in @(Spisak ('/api/attributes?search=' + $PREFIKS + '&pageSize=100'))) {
        Zayavka ($api + '/api/attributes/' + $red.id) 'DELETE' $null $token | Out-Null
    }

    foreach ($red in @(Spisak ('/api/brands?search=' + $PREFIKS + '&pageSize=100'))) {
        Zayavka ($api + '/api/brands/' + $red.id) 'DELETE' $null $token | Out-Null
    }

    # Decata predi roditelite: kategoriya s deca se otkazva s 409.
    $darvo = @(RazganatoDarvo (Spisak '/api/categories')) |
        Where-Object { $_.slug -like ($PREFIKS + '*') } |
        Sort-Object -Property depth -Descending

    foreach ($vazel in $darvo) {
        Zayavka ($api + '/api/categories/' + $vazel.id) 'DELETE' $null $token | Out-Null
    }

    foreach ($red in @(Spisak ('/api/redirects?search=' + $PREFIKS + '&pageSize=200'))) {
        Zayavka ($api + '/api/redirects/' + $red.id) 'DELETE' $null $token | Out-Null
    }
}

Write-Host 'Pochistvane sled predishen pusk...' -ForegroundColor DarkGray
Pochisti

# --- Scenata ------------------------------------------------------------
# Vsyaka podgotvitelna stapka si ima SVOYA proverka. V Etap 4 sazdavaneto na
# grupa se provali tiho i sledvashtata zayavka padna s 400 za prazno id -
# greshkata socheshe kam atributa, a prichinata beshe v grupata.

function Sazday([string]$pat, $telo) {
    $o = Zayavka ($api + $pat) 'POST' (Json $telo) $token

    if ($o.Kod -ne 201 -and $o.Kod -ne 200) { return '' }

    return [string](Obekt $o.Telo).id
}

$scenaOk = $true

$koren = Sazday '/api/categories' @{
    parentId = $null
    name     = $IME_KOREN
    slug     = $PREFIKS + '-pisalki'
    description = $OPISANIE
}

$pero = Sazday '/api/categories' @{
    parentId = $koren
    name     = $IME_KOREN + ' pero'
    slug     = $PREFIKS + '-peroderzhki'
}

$roleri = Sazday '/api/categories' @{
    parentId = $koren
    name     = $IME_KOREN + ' roleri'
    slug     = $PREFIKS + '-roleri'
}

$skrita = Sazday '/api/categories' @{
    parentId = $koren
    name     = $IME_KOREN + ' skrita'
    slug     = $PREFIKS + '-skrita'
}

if ($skrita) {
    # Skrita ot menyuto: blokat s podkategorii ne tryabva da ya pokazva (kriteriy 8).
    Zayavka ($api + '/api/categories/' + $skrita) 'PUT' (Json @{
        parentId        = $koren
        name            = $IME_KOREN + ' skrita'
        slug            = $PREFIKS + '-skrita'
        isActive        = $true
        showInMenu      = $false
    }) $token | Out-Null
}

$marka = Sazday '/api/brands' @{ name = 'Marka ' + $PREFIKS; slug = $PREFIKS + '-marka' }

$cvyat = Sazday '/api/attributes' @{
    name         = $IME_CVYAT
    slug         = $PREFIKS + '-cvyat'
    inputKind    = 'Swatch'
    isVariantAxis = $true
    isFilterable = $true
    helpText     = $POMOSHT
}

$material = Sazday '/api/attributes' @{
    name         = $IME_MATERIAL
    slug         = $PREFIKS + '-material'
    inputKind    = 'Select'
    isVariantAxis = $false
    isFilterable = $true
    helpText     = $POMOSHT
}

$scenaOk = $koren -and $pero -and $roleri -and $skrita -and $marka -and $cvyat -and $material

Otchet '1. Scenata trugva: dve kategorii, skrita podkategoriya, marka i dva atributa' $scenaOk `
    ('koren: ' + $koren + ' marka: ' + $marka + ' cvyat: ' + $cvyat)

if (-not $scenaOk) {
    Write-Host 'Bez scena ostalnite proverki nyamat smisal.' -ForegroundColor Red
    exit 1
}

function Stoynost([string]$atribut, [string]$ime, [string]$slug, [string]$hex) {
    $telo = @{ name = $ime; slug = $slug }
    if ($hex) { $telo['swatchHex'] = $hex }

    return Sazday ('/api/attributes/' + $atribut + '/values') $telo
}

$cheren = Stoynost $cvyat $IME_CHEREN 'cheren' '#141413'
$sin = Stoynost $cvyat $IME_SIN 'sin' '#2F4B6B'
$zelen = Stoynost $cvyat $IME_ZELEN 'zelen' '#2F6B4F'
$mesing = Stoynost $material $IME_MESING 'mesing' ''
$smola = Stoynost $material $IME_SMOLA 'smola' ''

Otchet '2. Stoynostite na dvata atributa se sazdavat' `
    ($cheren -and $sin -and $zelen -and $mesing -and $smola) `
    ('cheren: ' + $cheren + ' mesing: ' + $mesing)

# Naborat e na KORENA: podkategoriite go nasledyavat (R37). Cvetat e
# promotiran (R66) - proverka 20 go chete ot otgovora.
$nabor = Zayavka ($api + '/api/categories/' + $koren + '/attributes') 'PUT' (Json @{
    attributes = @(
        @{ attributeId = $cvyat; isCollapsed = $false; isPromoted = $true },
        @{ attributeId = $material; isCollapsed = $false; isPromoted = $false }
    )
}) $token

Otchet '3. Filtrite na korena se zadavat, s edin promotiran' ($nabor.Kod -eq 200) `
    ('kod: ' + $nabor.Kod)

# --- Snimka -------------------------------------------------------------
# Publikuvaneto iska snimka (R42), a kartata ya pokazva. Edna stiga za
# vsichki produkti: proverkata e za spisaka, ne za galeriyata.

function KachiSnimka([string]$token) {
    # Snimkata se RISUVA, a ne se slaga gotova v skripta: bibliotekata ot
    # Etap 2 otkazva mnogo malkite snimki s `media.too_small`, a skriptat
    # tryabva da ostane chista ASCII. Edin piksel minava proverkata po podpis
    # i pada na razmera - tochno tova stana pri parviya pusk.
    Add-Type -AssemblyName System.Drawing

    $risunka = New-Object System.Drawing.Bitmap 900, 600
    $platno = [System.Drawing.Graphics]::FromImage($risunka)
    $platno.Clear([System.Drawing.Color]::FromArgb(47, 75, 107))
    $platno.Dispose()

    $potok = New-Object System.IO.MemoryStream
    $risunka.Save($potok, [System.Drawing.Imaging.ImageFormat]::Png)
    $risunka.Dispose()

    $png = $potok.ToArray()
    $potok.Dispose()

    $granica = 'p07-' + [Guid]::NewGuid().ToString('N')
    $noviRed = "`r`n"

    $nachalo = [Text.Encoding]::ASCII.GetBytes(
        '--' + $granica + $noviRed +
        'Content-Disposition: form-data; name="file"; filename="p07.png"' + $noviRed +
        'Content-Type: image/png' + $noviRed + $noviRed)

    $kray = [Text.Encoding]::ASCII.GetBytes($noviRed + '--' + $granica + '--' + $noviRed)

    $telo = New-Object byte[] ($nachalo.Length + $png.Length + $kray.Length)
    [Array]::Copy($nachalo, 0, $telo, 0, $nachalo.Length)
    [Array]::Copy($png, 0, $telo, $nachalo.Length, $png.Length)
    [Array]::Copy($kray, 0, $telo, $nachalo.Length + $png.Length, $kray.Length)

    try {
        $o = Invoke-WebRequest -Uri ($api + '/api/media') -Method POST `
            -Headers @{ Authorization = 'Bearer ' + $token } `
            -ContentType ('multipart/form-data; boundary=' + $granica) `
            -Body $telo -UseBasicParsing -TimeoutSec 90

        return [string](Obekt ([string]$o.Content)).media.id
    }
    catch {
        return ''
    }
}

$snimka = KachiSnimka $token

Otchet '4. Snimkata se kachva v bibliotekata' ([bool]$snimka) ('id: ' + $snimka)

# --- Produktite ---------------------------------------------------------
# Sazdavane + snimka + publikuvane: tri zayavki na produkt. Kriteriy 1 iska
# 60+ produkta v edna kategoriya, zatova rolerite sa 52 - nad 48-te na
# stranica, s nepalna vtora stranica.

function SazdayProdukt {
    param(
        [string]$kategoriya,
        [string]$ime,
        [string]$slug,
        [decimal]$cena,
        [int]$nalichnost,
        [string]$sku
    )

    $id = Sazday '/api/products' @{
        name                = $ime
        slug                = $slug
        kind                = 'Instrument'
        categoryId          = $kategoriya
        brandId             = $marka
        shortDescription    = $ime
        description         = '<p>' + $ime + '</p>'
        manufacturerName    = 'Manufacturer ' + $PREFIKS
        manufacturerAddress = 'Sofia 1'

        # R42 izbroyava lipsite pri publikuvane, i otgovornoto lice v ES e edna
        # ot tyah. Bez nego `publish` varshta `published: false` s prichinata -
        # tochno kakto tryabva, i tochno tova spana parviya pusk na skripta.
        euResponsibleName    = 'Responsible ' + $PREFIKS
        euResponsibleAddress = 'Sofia 1'

        sku                 = $sku
        price               = $cena
        stock               = $nalichnost
    }

    if (-not $id) { return '' }

    if ($snimka) {
        Zayavka ($api + '/api/products/' + $id + '/images') 'PUT' (Json @{
            images = @(@{ id = $null; mediaAssetId = $snimka; role = 'Main'; altText = $ime })
        }) $token | Out-Null
    }

    $publikuvan = Zayavka ($api + '/api/products/' + $id + '/publish') 'POST' $null $token

    # Uspeshniyat `publish` varshta SAMIYA produkt (`status: "Published"`), a
    # ne obvivkata s `published` - obvivkata izliza samo pri nepalen produkt,
    # i to s 400. Zatova se pita za sastoyanieto.
    #
    # Otkazat se PECHATA. "a:  b:  c: " ne kazva nishto; otgovorat na
    # `publish` izbroyava tochno koe lipsva (R42) i spestyava polovin chas.
    if ($publikuvan.Kod -ne 200 -or (Obekt $publikuvan.Telo).status -ne 'Published') {
        Write-Host ('       publish ' + $slug + ' -> ' + $publikuvan.Kod + ' ' +
            $publikuvan.Telo) -ForegroundColor DarkGray

        return ''
    }

    return $id
}

Write-Host 'Sazdavane na 55 produkta...' -ForegroundColor DarkGray

# Tri produkta v "peroderzhki", s izbroimi stoynosti - vsyako chislo po-dolu
# izliza ot tezi tri reda:
#   A - cheren (40 lv, naltchen) i sin (60 lv, izcherpan), mesing
#   B - cheren (120 lv, nalichen), smola
#   C - zelen (900 lv, izcherpan), mesing
$a = SazdayProdukt $pero ($IME_PRODUKT + ' A') ($PREFIKS + '-pisalka-a') 40 3 ($PREFIKS + '-A-1')
$b = SazdayProdukt $pero ($IME_PRODUKT + ' B') ($PREFIKS + '-pisalka-b') 120 5 ($PREFIKS + '-B-1')
$c = SazdayProdukt $pero ($IME_PRODUKT + ' C') ($PREFIKS + '-pisalka-c') 900 0 ($PREFIKS + '-C-1')

$produktiOk = $a -and $b -and $c

Otchet '5. Trite produkta se sazdavat i se publikuvat' $produktiOk `
    ('a: ' + $a + ' b: ' + $b + ' c: ' + $c)

if (-not $produktiOk) {
    Write-Host 'Bez publikuvani produkti spisakat nyama kakvo da pokazhe.' -ForegroundColor Red
    exit 1
}

function PrviVariant([string]$produkt) {
    $o = Zayavka ($api + '/api/products/' + $produkt + '/variants') 'GET' $null $token

    if ($o.Kod -ne 200) { return '' }

    $redove = Masiv $o.Telo

    if ($redove.Count -eq 0) { return '' }

    return [string]$redove[0].id
}

function ZadayOs([string]$produkt, [decimal]$cena, [int]$nalichnost, [string]$stoynost, [string]$sku) {
    $variant = PrviVariant $produkt

    if (-not $variant) { return $false }

    $o = Zayavka ($api + '/api/variants/' + $variant) 'PUT' (Json @{
        sku      = $sku
        price    = $cena
        stock    = $nalichnost
        isActive = $true
        axes     = @(@{ attributeId = $cvyat; attributeValueId = $stoynost })
    }) $token

    return $o.Kod -eq 200
}

function DobaviVariant([string]$produkt, [decimal]$cena, [int]$nalichnost, [string]$stoynost, [string]$sku) {
    $o = Zayavka ($api + '/api/products/' + $produkt + '/variants') 'POST' (Json @{
        sku      = $sku
        price    = $cena
        stock    = $nalichnost
        isActive = $true
        axes     = @(@{ attributeId = $cvyat; attributeValueId = $stoynost })
    }) $token

    return $o.Kod -eq 201 -or $o.Kod -eq 200
}

function ZadaySvoystvo([string]$produkt, [string]$stoynost) {
    $o = Zayavka ($api + '/api/products/' + $produkt + '/specs') 'PUT' (Json @{
        specs = @(@{ attributeId = $material; attributeValueId = $stoynost; rawValue = $null })
    }) $token

    return $o.Kod -eq 200
}

$osiOk = (ZadayOs $a 40 3 $cheren ($PREFIKS + '-A-1')) -and
    (DobaviVariant $a 60 0 $sin ($PREFIKS + '-A-2')) -and
    (ZadayOs $b 120 5 $cheren ($PREFIKS + '-B-1')) -and
    (ZadayOs $c 900 0 $zelen ($PREFIKS + '-C-1'))

$svoystvaOk = (ZadaySvoystvo $a $mesing) -and (ZadaySvoystvo $b $smola) -and
    (ZadaySvoystvo $c $mesing)

Otchet '6. Variantite poluchavat cvyat, a produktite - material' ($osiOk -and $svoystvaOk) `
    ('osi: ' + $osiOk + ' svoystva: ' + $svoystvaOk)

# 52 rolera za strniciraneto: 48 na parvata stranica, 4 na vtorata.
$mnogo = 0

for ($nomer = 1; $nomer -le 52; $nomer++) {
    $ime = 'Roler ' + $PREFIKS + ' ' + $nomer.ToString('00')
    $slug = $PREFIKS + '-roler-' + $nomer.ToString('00')

    if (SazdayProdukt $roleri $ime $slug (10 + $nomer) ($nomer % 3) ($PREFIKS + '-R-' + $nomer.ToString('00'))) {
        $mnogo++
    }
}

Otchet '7. Petdeset i dva rolera se publikuvat' ($mnogo -eq 52) ('publikuvani: ' + $mnogo)

# --- Publichniyat katalog -----------------------------------------------
# Bez token: publichniyat katalog e za vseki posetitel (R60).

function Katalog([string]$slug, [string]$parametri = '') {
    $adres = $api + '/api/catalog/category/' + $slug
    if ($parametri) { $adres = $adres + '?' + $parametri }

    $o = Zayavka $adres

    if ($o.Kod -ne 200) { return $null }

    return Obekt $o.Telo
}

$peroStranica = Katalog ($PREFIKS + '-peroderzhki')

Otchet '8. Kategoriynata stranica se otvarya ANONIMNO' `
    ($null -ne $peroStranica -and $peroStranica.total -eq 3) `
    ('total: ' + $(if ($peroStranica) { $peroStranica.total } else { 'nyama' }))

$roleriStranica = Katalog ($PREFIKS + '-roleri')

# Kriteriy 1: 48 na stranica, ostatakat na vtorata.
$vtora = Katalog ($PREFIKS + '-roleri') 'page=2'

Otchet '9. Kriteriy 1: 48 na parvata stranica, 4 na vtorata' `
    ($roleriStranica -and $roleriStranica.items.Count -eq 48 -and
     $roleriStranica.pages -eq 2 -and $vtora -and $vtora.items.Count -eq 4) `
    ('parva: ' + $roleriStranica.items.Count + ' vtora: ' + $vtora.items.Count)

# Kriteriy 2, parvata polovina: dve stoynosti ot edin tip - OBEDINENIE.
$cvyatKlyuch = $PREFIKS + '-cvyat'
$materialKlyuch = $PREFIKS + '-material'

$edin = Katalog ($PREFIKS + '-peroderzhki') ($cvyatKlyuch + '=zelen')
$dva = Katalog ($PREFIKS + '-peroderzhki') ($cvyatKlyuch + '=cheren,zelen')

Otchet '10. Kriteriy 2: dve stoynosti ot edin tip davat obedinenieto' `
    ($edin -and $dva -and $edin.total -eq 1 -and $dva.total -eq 3) `
    ('zelen: ' + $edin.total + ' cheren+zelen: ' + $dva.total)

# Kriteriy 2, vtorata polovina: dva tipa - SECHENIE.
$sechenie = Katalog ($PREFIKS + '-peroderzhki') ($cvyatKlyuch + '=cheren&' + $materialKlyuch + '=smola')

Otchet '11. Kriteriy 2: dva tipa davat sechenieto' `
    ($sechenie -and $sechenie.total -eq 1 -and $sechenie.items[0].id -eq $b) `
    ('total: ' + $sechenie.total)

function Faset($stranica, [string]$klyuch) {
    foreach ($faset in @($stranica.facets)) {
        if ($faset.key -eq $klyuch) { return $faset }
    }

    return $null
}

function Opciya($faset, [string]$stoynost) {
    foreach ($opciya in @($faset.options)) {
        if ($opciya.value -eq $stoynost) { return $opciya }
    }

    return $null
}

$cvetoveFaset = Faset $peroStranica $cvyatKlyuch

Otchet '12. Kriteriy 3: do vsyaka opciya stoi broy savpadeniya' `
    ($cvetoveFaset -and (Opciya $cvetoveFaset 'cheren').count -eq 2 -and
     (Opciya $cvetoveFaset 'sin').count -eq 1 -and
     (Opciya $cvetoveFaset 'zelen').count -eq 1) `
    ('cheren: ' + (Opciya $cvetoveFaset 'cheren').count)

# Kriteriy 4 i O33 - nay-vazhnata proverka tuk. Izborat na cvyat NE zanulyava
# ostanalite cvetove, zashtoto svoyat tip se broi BEZ svoya filtar. Inak
# vtoriyat cvyat stava nedostizhim.
$sledCheren = Katalog ($PREFIKS + '-peroderzhki') ($cvyatKlyuch + '=cheren')
$cvetovePosle = Faset $sledCheren $cvyatKlyuch
$materialPosle = Faset $sledCheren $materialKlyuch
$materialPredi = Faset $peroStranica $materialKlyuch

Otchet '13. Kriteriy 4: izborat ne zanulyava svoya tip' `
    ($cvetovePosle -and (Opciya $cvetovePosle 'sin').count -eq 1 -and
     (Opciya $cvetovePosle 'zelen').count -eq 1 -and
     (Opciya $cvetovePosle 'cheren').selected) `
    ('sin sled izbor: ' + (Opciya $cvetovePosle 'sin').count)

Otchet '14. O33: drugiyat tip se stesnyava' `
    ((Opciya $materialPredi 'mesing').count -eq 2 -and
     (Opciya $materialPosle 'mesing').count -eq 1) `
    ('mesing predi: ' + (Opciya $materialPredi 'mesing').count +
     ' sled: ' + (Opciya $materialPosle 'mesing').count)

# Kriteriy 3, vtorata polovina: opciya s nula e NEAKTIVNA, ne skrita.
$sledSmola = Katalog ($PREFIKS + '-peroderzhki') ($materialKlyuch + '=smola')
$cvetovePriSmola = Faset $sledSmola $cvyatKlyuch
$zelenPriSmola = Opciya $cvetovePriSmola 'zelen'

Otchet '15. Kriteriy 3: opciya s nula e neaktivna, ne skrita' `
    ($null -ne $zelenPriSmola -and $zelenPriSmola.count -eq 0 -and -not $zelenPriSmola.enabled) `
    ('zelen pri smola: ' + $(if ($zelenPriSmola) { $zelenPriSmola.count } else { 'lipsva' }))

# Kriteriy 5: chipove s klyuch i stoynost.
$chipove = @($sechenie.applied)

Otchet '16. Kriteriy 5: prilozhenite filtri sa chipove s klyuch i stoynost' `
    ($chipove.Count -eq 2 -and ($chipove | Where-Object { $_.key -eq $cvyatKlyuch -and $_.value -eq 'cheren' })) `
    ('chipove: ' + $chipove.Count)

# Kriteriy 6: dvete podredbi po cena sa obratni.
$nagore = Katalog ($PREFIKS + '-peroderzhki') 'sort=cena-nagore'
$nadolu = Katalog ($PREFIKS + '-peroderzhki') 'sort=cena-nadolu'

Otchet '17. Kriteriy 6: cena nagore i nadolu davat obratni spisaci' `
    ($nagore -and $nadolu -and $nagore.items[0].id -eq $a -and $nadolu.items[0].id -eq $c) `
    ('nagore: ' + $nagore.items[0].minPrice + ' nadolu: ' + $nadolu.items[0].minPrice)

# Kriteriy 6, vtorata polovina: "Preporachani" slaga nalichnite parvi.
# Pisalka C e izcherpana i e posledna, makar da e nay-novata.
$preporachani = Katalog ($PREFIKS + '-peroderzhki') 'sort=preporachani'
$posleden = $preporachani.items[$preporachani.items.Count - 1]

Otchet '18. Kriteriy 6: Preporachani slaga nalichnite predi izcherpanite' `
    ($posleden.id -eq $c -and $preporachani.items[0].inStock) `
    ('posleden: ' + $posleden.name)

# Nepoznata podredba i nepoznat filtar: 400 s kod, ne tiha podredba.
$greshnaPodredba = Zayavka ($api + '/api/catalog/category/' + $PREFIKS + '-peroderzhki?sort=populyarnost')
$greshenFiltar = Zayavka ($api + '/api/catalog/category/' + $PREFIKS + '-peroderzhki?nyama-takav=x')
$greshnaStoynost = Zayavka ($api + '/api/catalog/category/' + $PREFIKS + '-peroderzhki?' + $cvyatKlyuch + '=nyama')

Otchet '19. Nepoznata podredba, nepoznat filtar i nepoznata stoynost davat 400' `
    ($greshnaPodredba.Kod -eq 400 -and (Kod $greshnaPodredba.Telo) -eq 'catalog.unknown_sort' -and
     $greshenFiltar.Kod -eq 400 -and (Kod $greshenFiltar.Telo) -eq 'catalog.unknown_filter' -and
     $greshnaStoynost.Kod -eq 400) `
    ('podredba: ' + $greshnaPodredba.Kod + ' filtar: ' + $greshenFiltar.Kod +
     ' stoynost: ' + $greshnaStoynost.Kod)

Otchet '20. R66: promotiraniyat filtar se kazva v otgovora' `
    ((Faset $peroStranica $cvyatKlyuch).isPromoted -and
     -not (Faset $peroStranica $materialKlyuch).isPromoted) `
    ('cvyat promotiran: ' + (Faset $peroStranica $cvyatKlyuch).isPromoted)

# R37: podkategoriyata nasledyava filtrite na korena.
$korenStranica = Katalog ($PREFIKS + '-pisalki')
$klyuchovePero = @($peroStranica.facets | ForEach-Object { $_.key })
$klyuchoveKoren = @($korenStranica.facets | ForEach-Object { $_.key })

Otchet '21. R37: podkategoriyata nasledyava filtrite na korena' `
    (($klyuchovePero -join ',') -eq ($klyuchoveKoren -join ',')) `
    ('pero: ' + ($klyuchovePero -join ',') + ' koren: ' + ($klyuchoveKoren -join ','))

# Kriteriy 8: skritata podkategoriya ne e plochka.
$plochki = @($korenStranica.subcategories | ForEach-Object { $_.slug })

Otchet '22. Kriteriy 8: skritata podkategoriya ne e plochka' `
    ($plochki -contains ($PREFIKS + '-peroderzhki') -and
     $plochki -contains ($PREFIKS + '-roleri') -and
     -not ($plochki -contains ($PREFIKS + '-skrita'))) `
    ('plochki: ' + ($plochki -join ','))

# Kriteriy 12: diapazon pri razlichni varianti i "Izcherpan" pri nula.
$kartaA = $peroStranica.items | Where-Object { $_.id -eq $a }
$kartaC = $peroStranica.items | Where-Object { $_.id -eq $c }

Otchet '23. Kriteriy 12: diapazon cena pri razlichni varianti' `
    ($kartaA.isPriceRange -and $kartaA.minPrice -eq 40 -and $kartaA.maxPrice -eq 60) `
    ('ot: ' + $kartaA.minPrice + ' do: ' + $kartaA.maxPrice)

Otchet '24. Kriteriy 12: izcherpaniyat produkt go kazva' `
    (-not $kartaC.inStock -and $kartaA.inStock) `
    ('C nalichen: ' + $kartaC.inStock + ' A nalichen: ' + $kartaA.inStock)

# R68: mostrite sa ot variantite, izcherpaniyat cvyat se vizhda.
$mostriA = @($kartaA.swatches)
$sinMostra = $mostriA | Where-Object { $_.name -eq $IME_SIN }

Otchet '25. R68: mostrite sa ot variantite, izcherpaniyat cvyat se vizhda' `
    ($mostriA.Count -eq 2 -and $null -ne $sinMostra -and -not $sinMostra.inStock) `
    ('mostri: ' + $mostriA.Count)

# R48 i R69: dvoynoto oboznachavane idva ot sarvara.
$ochakvaniLeva = [Math]::Round(40 * 1.95583, 2)

Otchet '26. R48: levovete sa v otgovora, ne se smyatat v brauzara' `
    ($kartaA.minPriceBgn -eq $ochakvaniLeva) `
    ('levove: ' + $kartaA.minPriceBgn + ' ochakvani: ' + $ochakvaniLeva)

# R37 i kartata: svoystvata sa ot nabora na kategoriyata.
$svoystvaA = @($kartaA.specs)

Otchet '27. Svoystvata v kartata sa ot nabora na kategoriyata' `
    ($svoystvaA.Count -ge 1 -and $svoystvaA[0].value -eq $IME_MESING) `
    ('svoystva: ' + $svoystvaA.Count)

# R70 i kriteriy 9: prazniyat rezultat pazi filtrite i predlaga.
$prazno = Katalog ($PREFIKS + '-peroderzhki') ($cvyatKlyuch + '=zelen&' + $materialKlyuch + '=smola')

Otchet '28. Kriteriy 9: prazniyat rezultat pazi filtrite i predlaga produkti' `
    ($prazno -and $prazno.total -eq 0 -and @($prazno.applied).Count -eq 2 -and
     @($prazno.suggestions).Count -gt 0) `
    ('total: ' + $prazno.total + ' chipove: ' + @($prazno.applied).Count +
     ' predlozheniya: ' + @($prazno.suggestions).Count)

# Cenoviyat filtar e spisak ot intervali (makedat go risuva s otmetki).
$evtini = Katalog ($PREFIKS + '-roleri') 'cena=0-25'
$dvaIntervala = Katalog ($PREFIKS + '-roleri') 'cena=0-25,50-100'

Otchet '29. Cenoviyat filtar priema i dva intervala navednaz' `
    ($evtini -and $dvaIntervala -and $dvaIntervala.total -gt $evtini.total) `
    ('edin: ' + $evtini.total + ' dva: ' + $dvaIntervala.total)

# --- Sarvarnoto rendirane (kriteriy 7 i 11) -----------------------------
# R1 i R67: sashtata stranica se rendira i ot sarvara. Proverkata tuk e po
# HTML-a, ne po JSON-a: dvete rendiraniya hranyat edin iztochnik, no samo
# HTML-at kazva dali posetitel BEZ JavaScript vizhda spisak, filtri i trohi.

$POKAZANI = Duma @(0x041F, 0x043E, 0x043A, 0x0430, 0x0437, 0x0430, 0x043D, 0x0438)
$POKAZHI = Duma @(0x041F, 0x043E, 0x043A, 0x0430, 0x0436, 0x0438)
$IZCHERPAN = Duma @(0x0418, 0x0437, 0x0447, 0x0435, 0x0440, 0x043F, 0x0430, 0x043D)
$NYAMA = Duma @(0x041D, 0x044F, 0x043C, 0x0430)
$VIZH_V_MAGAZINA = Duma @(0x0412, 0x0438, 0x0436, 0x0020, 0x0432, 0x0020, 0x043C, 0x0430, 0x0433, 0x0430, 0x0437, 0x0438, 0x043D, 0x0430)
$PROMOTIRAN = Duma @(0x041F, 0x0440, 0x043E, 0x043C, 0x043E, 0x0442, 0x0438, 0x0440, 0x0430, 0x043D)

function Html([string]$pat) {
    $o = Zayavka ($api + $pat) 'GET' $null $null 'text/html'

    if ($o.Kod -ne 200) { return '' }

    return $o.Telo
}

$htmlRoleri = Html ('/kategoriya/' + $PREFIKS + '-roleri')
$spisakRoleri = Mezhdu $htmlRoleri '<ol id="spisak">' '</ol>'

Otchet '30. Kriteriy 7: sarvarat rendira zaglavie, broy i 48 karti' `
    ($htmlRoleri -match '<h1>' -and
     $htmlRoleri -match [regex]::Escape($POKAZANI) -and
     (Broy $spisakRoleri '<article>') -eq 48) `
    ('karti: ' + (Broy $spisakRoleri '<article>'))

# Trohite sa v obvivkata, ne v chasticata - zatova se proveryavat otdelno.
# Korenat i deteto sa dve: pod dve trohi obvivkata ne risuva navigaciya.
$trohi = Mezhdu $htmlRoleri '<nav aria-label="' '</nav>'

Otchet '31. Kriteriy 7: trohite vodyat ot korena do kategoriyata' `
    ($trohi -match [regex]::Escape('/kategoriya/' + $PREFIKS + '-pisalki') -and
     $htmlRoleri -match 'aria-current="page"') `
    ('trohi: ' + $(if ($trohi) { 'ima' } else { 'nyama' }))

# R62: pod "Zaredi oshte" stoi ISTINSKA vrazka kam stranica 2, s rel=next.
Otchet '32. R62: istinska vrazka kam stranica 2 s rel=next' `
    ($htmlRoleri -match 'rel="next"' -and
     $htmlRoleri -match [regex]::Escape('/kategoriya/' + $PREFIKS + '-roleri?page=2')) `
    ''

# Vrazkata kam sledvashtata stranica nosi FILTRITE: stranica 2 na drug
# spisak e druga stranica. Cenite na rolerite sa 11-62, zatova `cena=0-100`
# gi ostavya vsichkite 52 - tochno dve stranici.
$filtriranoHtml = Html ('/kategoriya/' + $PREFIKS + '-roleri?cena=0-100&sort=cena-nagore')

Otchet '33. Vrazkata kam stranica 2 pazi filtrite i podredbata' `
    ($filtriranoHtml -match [regex]::Escape('cena=0-100') -and
     $filtriranoHtml -match [regex]::Escape('sort=cena-nagore') -and
     $filtriranoHtml -match [regex]::Escape('page=2')) `
    ''

# Kriteriy 7, vtorata polovina: filtrite sa forma s metod GET i otmetki.
# Bez tova stranicata bez JavaScript pokazva filtri, koito ne rabotyat.
$formaRoleri = Mezhdu $htmlRoleri '<form method="get"' '</form>'

Otchet '34. Kriteriy 7: filtrite sa forma s metod GET, otmetki i broeve' `
    ($formaRoleri -match 'type="checkbox"' -and
     $formaRoleri -match 'name="cena"' -and
     $htmlRoleri -match [regex]::Escape('>' + $POKAZHI + '<')) `
    ''

# Zasada ot 7.6: pomoshtnicite na Razor izpuskat buleviya atribut pri false.
# Ako se poyavi `checked="False"`, brauzarat go chete kato ISTINA i otmyata
# vsichki kutiyki. Zatova nizat ne tryabva da go ima nikade.
$htmlSFiltar = Html ('/kategoriya/' + $PREFIKS + '-peroderzhki?' + $cvyatKlyuch + '=cheren')

Otchet '35. Otmetkata na prilozheniya filtar e vdignata, bez checked="False"' `
    ($htmlSFiltar -notmatch 'checked="False"' -and
     $htmlSFiltar -notmatch 'disabled="False"' -and
     $htmlSFiltar -match 'checked="checked"') `
    ''

# Kriteriy 11: strukturiranite danni na kolekciyata.
$jsonLd = $htmlRoleri -match 'CollectionPage' -and $htmlRoleri -match 'ItemList'

Otchet '36. Kriteriy 11: CollectionPage i ItemList sa v stranicata' `
    ($jsonLd -and $htmlRoleri -match 'numberOfItems' -and
     $htmlRoleri -match 'BreadcrumbList') `
    ''

# R54 i R56: chistata stranica e kanonichna i se indeksira, a filtriranata
# nosi `noindex, follow` - inak Google indeksira 2^n kombinacii ot filtri.
$kanonichen = Mezhdu $htmlRoleri '<link rel="canonical" href="' '"'
$robotiChisti = Mezhdu $htmlRoleri '<meta name="robots" content="' '"'
$robotiSFiltar = Mezhdu $htmlSFiltar '<meta name="robots" content="' '"'

Otchet '37. Chistata stranica se indeksira, filtriranata e noindex, follow' `
    ($kanonichen -match [regex]::Escape('/kategoriya/' + $PREFIKS + '-roleri') -and
     $robotiChisti -notmatch 'noindex' -and
     $robotiSFiltar -match 'noindex' -and $robotiSFiltar -match 'follow') `
    ('chisti: ' + $robotiChisti + ' s filtar: ' + $robotiSFiltar)

# Kriteriy 9 v HTML: prazniyat rezultat kazva KOY filtar e prichinata.
$praznoHtml = Html ('/kategoriya/' + $PREFIKS + '-peroderzhki?' + $cvyatKlyuch +
    '=zelen&' + $materialKlyuch + '=smola')

Otchet '38. Kriteriy 9: prazniyat rezultat v HTML kazva koy filtar e prichinata' `
    ($praznoHtml -match [regex]::Escape($NYAMA) -and
     $praznoHtml -match [regex]::Escape($IME_ZELEN) -and
     (Broy (Mezhdu $praznoHtml '<ol id="spisak">' '</ol>') '<article>') -eq 0) `
    ''

# Kriteriy 12 v HTML: izcherpaniyat produkt go kazva i bez JavaScript.
$htmlPero = Html ('/kategoriya/' + $PREFIKS + '-peroderzhki')

Otchet '39. Kriteriy 12: "Izcherpan" se vizhda i bez JavaScript' `
    ($htmlPero -match [regex]::Escape($IZCHERPAN) -and
     $htmlPero -match [regex]::Escape($IME_MESING)) `
    ''

# --- Tarseneto (kriteriy 10) --------------------------------------------

$PISALK = Duma @(0x041F, 0x0438, 0x0441, 0x0430, 0x043B, 0x043A)

function Tarsene([string]$zayavka, [string]$parametri = '') {
    $adres = $api + '/api/catalog/search?q=' + [Uri]::EscapeDataString($zayavka)
    if ($parametri) { $adres = $adres + '&' + $parametri }

    $o = Zayavka $adres

    if ($o.Kod -ne 200) { return $null }

    return Obekt $o.Telo
}

# Kriteriy 10: artikulniyat nomer namira TOCHNO edin produkt. Variantat nosi
# SKU-to (R39), zatova tarseneto pita i tablicata na variantite - inache
# klientat, koyto chete nomera ot kutiyata, ne namira nishto.
$poSku = Tarsene ($PREFIKS + '-A-2')

Otchet '40. Kriteriy 10: tarseneto po artikulen nomer namira produkta' `
    ($poSku -and $poSku.total -eq 1 -and $poSku.items[0].id -eq $a) `
    ('total: ' + $(if ($poSku) { $poSku.total } else { 'nyama' }))

# Silnata forma na kirilskoto sravnenie, obeshtana v popravenata proverka 9
# na Etap 0: ednata i sashta duma s GLAVNI i s malki bukvi dava EDNAKAV
# broy. Dvata broya se sravnyavat edin s drug, a ne s postoyanno chislo -
# testovata baza e obshta i drugi proverki sashto sazdavat produkti s tazi
# duma v imeto.
$sGlavni = Tarsene $PISALK.ToUpperInvariant()
$sMalki = Tarsene $PISALK.ToLowerInvariant()

Otchet '41. Kriteriy 10: kirilicata se sravnyava bez oglej na regista' `
    ($sGlavni -and $sMalki -and $sGlavni.total -eq $sMalki.total -and $sGlavni.total -ge 3) `
    ('glavni: ' + $(if ($sGlavni) { $sGlavni.total } else { 'nyama' }) +
     ' malki: ' + $(if ($sMalki) { $sMalki.total } else { 'nyama' }))

# Tarseneto sashto ima filtri i podredba - sashtata usluga, sashtiyat adres.
$tarseneSFiltar = Tarsene $PISALK ($materialKlyuch + '=mesing')

Otchet '42. Tarseneto priema filtri i podredba kato kategoriyata' `
    ($tarseneSFiltar -and @($tarseneSFiltar.facets).Count -gt 0 -and
     $tarseneSFiltar.total -lt $sMalki.total) `
    ('bez filtar: ' + $sMalki.total + ' s filtar: ' + $tarseneSFiltar.total)

function Podskazki([string]$zayavka) {
    $o = Zayavka ($api + '/api/catalog/suggest?q=' + [Uri]::EscapeDataString($zayavka))

    if ($o.Kod -ne 200) { return $null }

    return Obekt $o.Telo
}

# Podskazkite sa v TRI grupi s zaglaviya. Edin obsht spisak ne razlichava
# "Pisalki" (kategoriya) ot "Pisalka p07 A" (produkt) - i posetitelyat ne
# znae kade shte go zavede izborat mu.
$podskazki = Podskazki $PISALK

Otchet '43. Podskazkite sa v tri grupi i produktite nosyat cena v dvete valuti' `
    ($podskazki -and @($podskazki.products).Count -gt 0 -and
     @($podskazki.categories).Count -gt 0 -and
     $null -ne $podskazki.products[0].priceBgn -and
     [bool]$podskazki.products[0].label) `
    ('produkti: ' + @($podskazki.products).Count +
     ' kategorii: ' + @($podskazki.categories).Count)

# Pod tri znaka podskazki nyama: "pi" savpada s polovin katalog i spisakat
# skacha pri vsyako natiskane.
$kratko = Podskazki 'pi'

Otchet '44. Pod tri znaka podskazki nyama' `
    ($kratko -and @($kratko.products).Count -eq 0 -and
     @($kratko.categories).Count -eq 0 -and @($kratko.brands).Count -eq 0) `
    ''

# Stranicata s rezultati e noindex: rezultatna stranica v indeksa na Google
# e dublirano sadarzhanie na kataloga.
$htmlTarsene = Html ('/tarsene?q=' + [Uri]::EscapeDataString($PISALK))
$robotiTarsene = Mezhdu $htmlTarsene '<meta name="robots" content="' '"'

Otchet '45. Stranicata /tarsene se rendira ot sarvara i e noindex, follow' `
    ($htmlTarsene -match '<h1>' -and
     (Broy (Mezhdu $htmlTarsene '<ol id="spisak">' '</ol>') '<article>') -ge 3 -and
     $robotiTarsene -match 'noindex' -and $robotiTarsene -match 'follow') `
    ('roboti: ' + $robotiTarsene)

# R59: nachalnata dava samo blokove s gotovi danni - novi produkti,
# kategorii i marki. Bez izmisleni blokove s prazno sadarzhanie.
$nachalna = Zayavka ($api + '/api/catalog/home')
$nachalnoTyalo = Obekt $nachalna.Telo

Otchet '46. R59: nachalnata dava novi produkti, kategorii i marki' `
    ($nachalna.Kod -eq 200 -and $nachalnoTyalo -and
     @($nachalnoTyalo.newProducts).Count -gt 0 -and
     @($nachalnoTyalo.categories).Count -gt 0 -and
     @($nachalnoTyalo.brands).Count -gt 0) `
    ('produkti: ' + @($nachalnoTyalo.newProducts).Count +
     ' kategorii: ' + @($nachalnoTyalo.categories).Count +
     ' marki: ' + @($nachalnoTyalo.brands).Count)

# --- Ekranite (proverka po fayl) ----------------------------------------
# Urokat ot Etap 4: skript, koyto proveryava samo API-to, ne kazva dali
# panelat i vitrinata stigat do novoto. Dvete nay-lesni za propuskane neshta
# ot tozi etap sa otmetkata "Promotiran" i vrazkata kam vitrinata.

function Tekst([string]$pat) {
    $palen = Join-Path $hranilishte $pat

    if (-not (Test-Path $palen)) { return '' }

    return [IO.File]::ReadAllText($palen, [Text.Encoding]::UTF8)
}

$ekrani = @(
    [pscustomobject]@{
        Pat  = 'frontend\admin\src\pages\KategoriyaFiltri.tsx'
        Dumi = @($PROMOTIRAN, 'isPromoted')
    },
    [pscustomobject]@{
        Pat  = 'frontend\admin\src\pages\ProduktForm.tsx'
        Dumi = @($VIZH_V_MAGAZINA)
    },
    [pscustomobject]@{
        Pat  = 'frontend\admin\src\pages\KategoriyaForm.tsx'
        Dumi = @($VIZH_V_MAGAZINA)
    },
    [pscustomobject]@{
        Pat  = 'frontend\storefront\src\App.tsx'
        Dumi = @('/kategoriya/', '/tarsene')
    },
    [pscustomobject]@{
        Pat  = 'frontend\storefront\src\pages\KatalogPage.tsx'
        # `isPromoted` se chete TUK, a ne v samiya komponent: razdelyaneto na
        # dvete mesta e rabota na stranicata, a komponentat samo risuva tova,
        # koeto mu e dadeno.
        Dumi = @('useKatalog', 'PromotiraniFiltri', 'isPromoted')
    },
    [pscustomobject]@{
        Pat  = 'frontend\storefront\src\components\katalog\PromotiraniFiltri.tsx'
        Dumi = @('aria-pressed')
    },
    [pscustomobject]@{
        Pat  = 'frontend\storefront\src\pages\Katalog.css'
        Dumi = @('.promo__opciya')
    }
)

$lipsvashtiEkrani = New-Object System.Collections.Generic.List[string]

foreach ($ekran in $ekrani) {
    $sadarzhanie = Tekst $ekran.Pat

    if (-not $sadarzhanie) {
        $lipsvashtiEkrani.Add($ekran.Pat + ' (nyama takav fayl)')
        continue
    }

    foreach ($duma in $ekran.Dumi) {
        if ($sadarzhanie -notmatch [regex]::Escape($duma)) {
            $lipsvashtiEkrani.Add($ekran.Pat + ' (nyama ' + $duma + ')')
        }
    }
}

Otchet '47. Panelat i vitrinata stigat do novoto ot tozi etap' `
    ($lipsvashtiEkrani.Count -eq 0) ($lipsvashtiEkrani -join '; ')

# Dvete rendiraniya hranyat EDIN iztochnik (R67): kontrolerat na stranicite
# vika sashtata usluga, koyato otgovarya i na React. Dva prepisa tuk se
# razminavat pri parviya nov filtar.
$kontroler = Tekst 'backend\src\Pero.Api\Controllers\SeoController.cs'

Otchet '48. R67: sarvarnoto rendirane vika sashtata usluga kato React' `
    ($kontroler -match 'ICatalogService' -and $kontroler -match 'CatalogQueryFactory') `
    ''

# --- Pochistvane --------------------------------------------------------

Pochisti

# Broyat sam ne kazva KAKVO e ostanalo, a tochno tova tryabva na sledvashtia
# pusk. Zatova ostatatsite se izbroyavat po ime.
$ostanali = New-Object System.Collections.Generic.List[string]

foreach ($red in @(Spisak ('/api/products?search=' + $PREFIKS + '&pageSize=100'))) {
    $ostanali.Add('produkt ' + $red.slug)
}

foreach ($red in @(Spisak ('/api/attributes?search=' + $PREFIKS + '&pageSize=100'))) {
    $ostanali.Add('atribut ' + $red.slug)
}

foreach ($red in @(Spisak ('/api/brands?search=' + $PREFIKS + '&pageSize=100'))) {
    $ostanali.Add('marka ' + $red.slug)
}

foreach ($vazel in @(RazganatoDarvo (Spisak '/api/categories'))) {
    if ($vazel.slug -like ($PREFIKS + '*')) { $ostanali.Add('kategoriya ' + $vazel.slug) }
}

foreach ($red in @(Spisak ('/api/redirects?search=' + $PREFIKS + '&pageSize=200'))) {
    $ostanali.Add('prenasochvane ' + $red.fromPath)
}

Otchet '49. Skriptat se chisti sled sebe si' ($ostanali.Count -eq 0) `
    ('ostatatsi: ' + $(if ($ostanali.Count -eq 0) { '0' } else { $ostanali -join ', ' }))

# --- Dokumentaciyata ----------------------------------------------------

$dokumenti = @(
    [pscustomobject]@{ Pat = 'docs\api.md'; Dumi = @('/api/catalog') },
    [pscustomobject]@{ Pat = 'docs\dnevnik.md'; Dumi = @('7.11', 'CatalogService') },
    [pscustomobject]@{ Pat = 'docs\plan.md'; Dumi = @('etap-07-katalog') }
)

$lipsvashti = New-Object System.Collections.Generic.List[string]

foreach ($dokument in $dokumenti) {
    $sadarzhanie = Tekst $dokument.Pat

    if (-not $sadarzhanie) {
        $lipsvashti.Add($dokument.Pat + ' (nyama takav fayl)')
        continue
    }

    $namerena = $false

    foreach ($duma in $dokument.Dumi) {
        if ($sadarzhanie -match [regex]::Escape($duma)) { $namerena = $true }
    }

    if (-not $namerena) {
        $lipsvashti.Add($dokument.Pat + ' (nyama nito edna ot: ' + ($dokument.Dumi -join ', ') + ')')
    }
}

Otchet '50. Dokumentaciyata e dopalnena za Etap 7' ($lipsvashti.Count -eq 0) `
    ($lipsvashti -join '; ')

# --- Kray ---------------------------------------------------------------
# API-to se spira TUK: varvyashtiyat process darzhi DLL-ite i bildat pada s
# MSB3027. Bildat, tsc i testovete se puskat sled tozi skript.

Get-Process -Name Pero.Api -ErrorAction SilentlyContinue | Stop-Process -Force

Write-Host ''
$cvyatNaReda = 'Green'
if ($script:uspeh -ne $script:obshto) { $cvyatNaReda = 'Red' }
Write-Host ('Rezultat: ' + $script:uspeh + ' ot ' + $script:obshto) -ForegroundColor $cvyatNaReda
Write-Host 'API-to e spryano zaradi bilda. Pusni .\tools\start.ps1, ako shte probvash v brauzara.' -ForegroundColor DarkGray
Write-Host ''

if ($script:uspeh -ne $script:obshto) { exit 1 }
