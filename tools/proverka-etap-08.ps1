#
# Pusni API-to (tools\start.ps1 ili dotnet run) i izpalni:
#   .\tools\proverka-etap-08.ps1
#
# Skriptat iska parolata na testovite profili, zashtoto sazdava scenata si
# prez API-to: kategoriya, marka, seriya, tri atributa, pisalka s dve osi i
# tri varianta, konsumativ, aksesoar i edin svalen produkt.
#   .\tools\proverka-etap-08.ps1 -Parola '...'
#
# Vsichko, koeto sazdava, nosi `p08` v imeto ili v adresa, i se trie i PREDI,
# i SLED puska - inak vtoriyat pusk pada s "zaet adres".
#
# Kray na proverkite po HTTP skriptat SPIRA Pero.Api: inache bildat pada s
# MSB3027, zashtoto varvyashtiyat process darzhi DLL-ite.
#
# Skriptat e CHISTA LATINICA. PowerShell 5.1 chete `.ps1` sas sistemnata
# kodova stranica, a ne UTF-8: kirilitsa, napisana direktno tuk, stiga do
# API-to razvalena. Zatova kirilskite imena se sglobyavat ot kodove (`Duma`).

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

function Tekst([string]$otnositelen) {
    $pat = Join-Path $hranilishte $otnositelen
    if (-not (Test-Path $pat)) { return '' }
    return [IO.File]::ReadAllText($pat, [Text.Encoding]::UTF8)
}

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

# Edna stoynost ot selektora, po ime. Zasada 3: svoystvoto se tarsi prez
# `PSObject.Properties`, ne prez `.`, zashtoto varhu masiv `.` lazhe.
function Stoynostta($os, [string]$ime) {
    foreach ($red in @($os.values)) {
        if ($red.name -eq $ime) { return $red }
    }

    return $null
}

function Osta($stranica, [string]$slug) {
    foreach ($os in @($stranica.axes)) {
        if ($os.slug -eq $slug) { return $os }
    }

    return $null
}

Write-Host ''
Write-Host 'Etap 8 - produktova stranica: varianti, galeriya, specifikacii' -ForegroundColor Cyan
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

$PREFIKS = 'p08'

# --- Imena na kirilica --------------------------------------------------
# Sglobyavat se ot kodove: samiyat skript ostava chista ASCII, a dannite,
# koito stigat do API-to, sa na kirilica - tochno kakvoto magazinat pishe.

$IME_KOREN = Duma @(0x041F, 0x0438, 0x0441, 0x0430, 0x043B, 0x043A, 0x0438, 0x0020, 0x0070, 0x0030, 0x0038)
$IME_PISALKA = Duma @(0x041F, 0x0438, 0x0441, 0x0430, 0x043B, 0x043A, 0x0430, 0x0020, 0x0070, 0x0030, 0x0038)
$IME_PATRON = Duma @(0x041F, 0x0430, 0x0442, 0x0440, 0x043E, 0x043D, 0x0447, 0x0435, 0x0020, 0x0070, 0x0030, 0x0038)
$IME_KALAF = Duma @(0x041A, 0x0430, 0x043B, 0x044A, 0x0444, 0x0020, 0x0070, 0x0030, 0x0038)
$IME_SVALEN = Duma @(0x0421, 0x0432, 0x0430, 0x043B, 0x0435, 0x043D, 0x0020, 0x0070, 0x0030, 0x0038)

$IME_CVYAT = Duma @(0x0426, 0x0432, 0x044F, 0x0442, 0x0020, 0x0070, 0x0030, 0x0038)
$IME_CHEREN = Duma @(0x0427, 0x0435, 0x0440, 0x0435, 0x043D)
$IME_SIN = Duma @(0x0421, 0x0438, 0x043D)
$IME_PERO = Duma @(0x0420, 0x0430, 0x0437, 0x043C, 0x0435, 0x0440, 0x0020, 0x0070, 0x0030, 0x0038)
$IME_MATERIAL = Duma @(0x041C, 0x0430, 0x0442, 0x0435, 0x0440, 0x0438, 0x0430, 0x043B, 0x0020, 0x0070, 0x0030, 0x0038)
$IME_MESING = Duma @(0x041C, 0x0435, 0x0441, 0x0438, 0x043D, 0x0433)
$IME_DALZHINA = Duma @(0x0414, 0x044A, 0x043B, 0x0436, 0x0438, 0x043D, 0x0430, 0x0020, 0x0070, 0x0030, 0x0038)
$IME_GRUPA = Duma @(0x041E, 0x0431, 0x0449, 0x0438, 0x0020, 0x0070, 0x0030, 0x0038)

$POMOSHT = Duma @(0x041A, 0x0430, 0x043A, 0x0432, 0x043E, 0x0020, 0x0437, 0x043D, 0x0430, 0x0447, 0x0438, 0x002E)
$OPISANIE = Duma @(0x041F, 0x044A, 0x0440, 0x0432, 0x043E, 0x002E, 0x0020, 0x0412, 0x0442, 0x043E, 0x0440, 0x043E, 0x002E)
$BEZOPASNOST = Duma @(0x041D, 0x0435, 0x0020, 0x0435, 0x0020, 0x0438, 0x0433, 0x0440, 0x0430, 0x0447, 0x043A, 0x0430, 0x002E)

# 'poslednite 30 dni' - tekstat do zachertanata cena (kriteriy 4) i 'lv.' -
# vtorata valuta (R48).
$TRIDESET_DNI = (Duma @(0x043F, 0x043E, 0x0441, 0x043B, 0x0435, 0x0434, 0x043D, 0x0438, 0x0442, 0x0435)) +
    ' 30 ' + (Duma @(0x0434, 0x043D, 0x0438))
$LEVA = Duma @(0x043B, 0x0432, 0x002E)

# --- Pochistvane --------------------------------------------------------
# Redat e obraten na zavisimostite: produktite parvi, inache kategoriyata,
# markata i atributite otkazvat s 409 - kakto tryabva.

function Spisak([string]$pat) {
    $o = Zayavka ($api + $pat) 'GET' $null $token

    if ($o.Kod -ne 200) { return @() }

    $razbrano = Obekt $o.Telo

    if ($null -eq $razbrano) { return @() }

    # Zasada 3 na PowerShell 5.1: `$obekt.items` varhu MASIV ne varshta null, a
    # parametriziranoto svoystvo `Item` na samiya masiv - toest istina. Zatova
    # se pita za SASHTESTVUVANETO na svoystvoto.
    if ($razbrano.PSObject.Properties['items']) { return [object[]]$razbrano.items }

    # A tuk e zasada 1 ot drugata i strana: masiv s EDIN element se razgazhda
    # do samiya obekt, znachi `-is [array]` e LAZHA za nego. Proverkata po tip
    # ostavyashe `/api/brands/{id}/series` s edna seriya kato 'prazen spisak',
    # seriyata ne se trieshe, markata otkazvashe s 409 'brand.has_series' i
    # vtoriyat pusk padashe na parvata proverka. Privezhdaneto kam [object[]]
    # varshi rabota i za edinichen obekt, i za masiv.
    return [object[]]$razbrano
}

# Zasada 5: `@($null)` NE e prazen masiv, a masiv s edin element - null.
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
    foreach ($red in @(Spisak ('/api/products?search=' + $PREFIKS + '&pageSize=100'))) {
        # Trie se samo ot koshcheto (R178), zatova parvo se mesti tam.
        Zayavka ($api + '/api/products/trash') 'POST' (Json @{ ids = @($red.id) }) $token | Out-Null
        Zayavka ($api + '/api/products/' + $red.id) 'DELETE' $null $token | Out-Null
    }

    foreach ($red in @(Spisak ('/api/attributes?search=' + $PREFIKS + '&pageSize=100'))) {
        Zayavka ($api + '/api/attributes/' + $red.id) 'DELETE' $null $token | Out-Null
    }

    foreach ($red in @(Spisak ('/api/attribute-groups'))) {
        if ($red.name -like ('*' + $PREFIKS + '*')) {
            Zayavka ($api + '/api/attribute-groups/' + $red.id) 'DELETE' $null $token | Out-Null
        }
    }

    foreach ($red in @(Spisak ('/api/tags?search=' + $PREFIKS + '&pageSize=100'))) {
        Zayavka ($api + '/api/tags/' + $red.id) 'DELETE' $null $token | Out-Null
    }

    # Seriite zhiveyat pod markata: trie se seriyata, posle markata.
    foreach ($red in @(Spisak ('/api/brands?search=' + $PREFIKS + '&pageSize=100'))) {
        foreach ($seriya in @(Spisak ('/api/brands/' + $red.id + '/series'))) {
            Zayavka ($api + '/api/series/' + $seriya.id) 'DELETE' $null $token | Out-Null
        }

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
# Vsyaka podgotvitelna stapka si ima SVOYA proverka: v Etap 4 sazdavaneto na
# grupa se provali tiho i sledvashtata zayavka padna s 400 za prazno id -
# greshkata socheshe kam atributa, a prichinata beshe v grupata.

function Sazday([string]$pat, $telo) {
    $o = Zayavka ($api + $pat) 'POST' (Json $telo) $token

    if ($o.Kod -ne 201 -and $o.Kod -ne 200) { return '' }

    return [string](Obekt $o.Telo).id
}

$koren = Sazday '/api/categories' @{
    parentId    = $null
    name        = $IME_KOREN
    slug        = $PREFIKS + '-pisalki'
    description = $OPISANIE
}

$marka = Sazday '/api/brands' @{ name = 'Marka ' + $PREFIKS; slug = $PREFIKS + '-marka' }

$seriya = ''

if ($marka) {
    $seriya = Sazday ('/api/brands/' + $marka + '/series') @{
        name = 'Seriya ' + $PREFIKS
        slug = $PREFIKS + '-seriya'
    }
}

$grupa = Sazday '/api/attribute-groups' @{ name = $IME_GRUPA }

$scenaOk = $koren -and $marka -and $seriya -and $grupa

Otchet '1. Scenata trugva: kategoriya, marka, seriya i atributna grupa' $scenaOk `
    ('koren: ' + $koren + ' marka: ' + $marka + ' seriya: ' + $seriya + ' grupa: ' + $grupa)

if (-not $scenaOk) {
    Write-Host 'Bez scena ostalnite proverki nyamat smisal.' -ForegroundColor Red
    exit 1
}

# Dve osi i edno svoystvo. Materialat e V GRUPA: bez grupa svoystvoto ne vliza
# v specifikaciite (R39), a kriteriy 6 iska imenno tablicata.
$cvyat = Sazday '/api/attributes' @{
    name              = $IME_CVYAT
    slug              = $PREFIKS + '-cvyat'
    inputKind         = 'Swatch'
    isVariantAxis     = $true
    isFilterable      = $true
    helpText          = $POMOSHT
}

$pero = Sazday '/api/attributes' @{
    name              = $IME_PERO
    slug              = $PREFIKS + '-pero'
    inputKind         = 'Select'
    isVariantAxis     = $true
    isFilterable      = $true
    helpText          = $POMOSHT
}

$material = Sazday '/api/attributes' @{
    name              = $IME_MATERIAL
    slug              = $PREFIKS + '-material'
    inputKind         = 'Select'
    isVariantAxis      = $false
    isFilterable      = $true
    helpText          = $POMOSHT
    attributeGroupId  = $grupa
}

$dalzhina = Sazday '/api/attributes' @{
    name              = $IME_DALZHINA
    slug              = $PREFIKS + '-dalzhina'
    inputKind         = 'Number'
    isVariantAxis     = $false
    isFilterable      = $false
    unit              = 'mm'
    attributeGroupId  = $grupa
}

Otchet '2. Chetirite atributa: dve osi, edin spisak v grupa i edno chislo' `
    ($cvyat -and $pero -and $material -and $dalzhina) `
    ('cvyat: ' + $cvyat + ' pero: ' + $pero + ' material: ' + $material + ' dalzhina: ' + $dalzhina)

function Stoynost([string]$atribut, [string]$ime, [string]$slug, [string]$hex) {
    $telo = @{ name = $ime; slug = $slug }
    if ($hex) { $telo['swatchHex'] = $hex }

    return Sazday ('/api/attributes/' + $atribut + '/values') $telo
}

$cheren = Stoynost $cvyat $IME_CHEREN 'cheren' '#141413'
$sin = Stoynost $cvyat $IME_SIN 'sin' '#2F4B6B'
$ef = Stoynost $pero 'EF' 'ef' ''
$m = Stoynost $pero 'M' 'm' ''
$mesing = Stoynost $material $IME_MESING 'mesing' ''

Otchet '3. Stoynostite na osite i na materiala se sazdavat' `
    ($cheren -and $sin -and $ef -and $m -and $mesing) `
    ('cheren: ' + $cheren + ' ef: ' + $ef + ' mesing: ' + $mesing)

# Naborat filtri na korena: kriteriy 11 iska SASHTITE filtri na stranicite za
# marka, seriya i tag, a te se vzimat ot naborite na kategoriite.
Zayavka ($api + '/api/categories/' + $koren + '/attributes') 'PUT' (Json @{
    attributes = @(
        @{ attributeId = $cvyat; sortOrder = 0; isCollapsed = $false; isPromoted = $true },
        @{ attributeId = $pero; sortOrder = 1; isCollapsed = $false; isPromoted = $false },
        @{ attributeId = $material; sortOrder = 2; isCollapsed = $true; isPromoted = $false }
    )
}) $token | Out-Null

$tag = Sazday '/api/tags' @{
    name      = 'Podarak ' + $PREFIKS
    slug      = $PREFIKS + '-podarak'
    kind      = 'Occasion'
    sortOrder = 0
}

Otchet '4. Tag ot vid povod se sazdava' ([bool]$tag) ('tag: ' + $tag)

# --- Snimkite -----------------------------------------------------------
# Galeriyata e kriteriy 5, a i publikuvaneto iska snimka (R42). Tri snimki s
# tri roli: glavna, do moneta (mashtab) i detayl - tochno naborat, koyto
# `GalleryRules` iska i chiyto red proveryava proverka 14.

function KachiSnimka([string]$token, [int]$chervenina = 47, [string]$ime = 'p08.png') {
    # Snimkata se RISUVA: bibliotekata ot Etap 2 otkazva mnogo malkite snimki
    # s `media.too_small`, a skriptat tryabva da ostane chista ASCII.
    Add-Type -AssemblyName System.Drawing

    $risunka = New-Object System.Drawing.Bitmap 900, 600
    $platno = [System.Drawing.Graphics]::FromImage($risunka)
    $platno.Clear([System.Drawing.Color]::FromArgb($chervenina, 75, 107))
    $platno.Dispose()

    $potok = New-Object System.IO.MemoryStream
    $risunka.Save($potok, [System.Drawing.Imaging.ImageFormat]::Png)
    $risunka.Dispose()

    $png = $potok.ToArray()
    $potok.Dispose()

    $granica = 'p08-' + [Guid]::NewGuid().ToString('N')
    $noviRed = "`r`n"

    $nachalo = [Text.Encoding]::ASCII.GetBytes(
        '--' + $granica + $noviRed +
        'Content-Disposition: form-data; name="file"; filename="' + $ime + '"' + $noviRed +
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

$snimkaGlavna = KachiSnimka $token 47 'p08-glavna.png'
$snimkaMashtab = KachiSnimka $token 107 'p08-mashtab.png'
$snimkaDetayl = KachiSnimka $token 170 'p08-detayl.png'

Otchet '5. Trite snimki se kachvat v bibliotekata' `
    ($snimkaGlavna -and $snimkaMashtab -and $snimkaDetayl) `
    ('glavna: ' + $snimkaGlavna)

# --- Produktite ---------------------------------------------------------

function SazdayProdukt {
    param(
        [string]$ime,
        [string]$slug,
        [string]$vid,
        [decimal]$cena,
        [int]$nalichnost,
        [string]$sku,
        [bool]$gravirane = $false,
        [string[]]$tagove = @()
    )

    $telo = @{
        name                 = $ime
        slug                 = $slug
        kind                 = $vid
        categoryId           = $koren
        brandId              = $marka
        productSeriesId      = $seriya
        shortDescription     = $ime
        description          = '<p>' + $OPISANIE + '</p>'
        manufacturerName     = 'Manufacturer ' + $PREFIKS
        manufacturerAddress  = 'Sofia 1'
        euResponsibleName    = 'Responsible ' + $PREFIKS
        euResponsibleAddress = 'Sofia 1'
        safetyWarnings       = $BEZOPASNOST
        sku                  = $sku
        price                = $cena
        stock                = $nalichnost
    }

    if ($gravirane) {
        $telo['engravingAllowed'] = $true
        $telo['engravingMaxChars'] = 26
        $telo['engravingPrice'] = 12
        $telo['engravingExtraDays'] = 2
    }

    if ($tagove.Count -gt 0) { $telo['tagIds'] = $tagove }

    return Sazday '/api/products' $telo
}

function Publikuvay([string]$id, [string]$slug) {
    $o = Zayavka ($api + '/api/products/' + $id + '/publish') 'POST' $null $token

    # Uspeshniyat `publish` varshta SAMIYA produkt; obvivkata s `published`
    # izliza samo pri nepalen produkt, i to s 400. Otkazat se PECHATA - R42
    # izbroyava tochno koe lipsva, i tova spestyava polovin chas.
    if ($o.Kod -ne 200 -or (Obekt $o.Telo).status -ne 'Published') {
        Write-Host ('       publish ' + $slug + ' -> ' + $o.Kod + ' ' + $o.Telo) -ForegroundColor DarkGray
        return $false
    }

    return $true
}

# Pisalkata e tip A: dve osi, tri varianta, gravirane i tag.
#
# Cenata trugva ot 130 i PADA na 100 po-dolu. Obratnoto ne varshi rabota:
# praviloto za 30 dni gleda VSICHKI ceni ot prozoreca, znachi ako 100 e bila v
# sila i po-rano, nay-niskata e 100 i namalenie nyama - kakvoto i da se e
# sluchilo po sredata. Parviyat pusk na tozi skript trugvashe ot 100, kachvashe
# na 130 i pak slagashe 100, posle chakashe zachertano 130: istoriyata s tri
# reda e po-silna ot namerenieto.
$pisalka = SazdayProdukt $IME_PISALKA ($PREFIKS + '-pisalka') 'Instrument' 130 5 `
    ($PREFIKS + '-CH-EF') $true @($tag)

Otchet '6. Pisalkata (tip A) se sazdava s gravirane i tag' ([bool]$pisalka) ('id: ' + $pisalka)

if (-not $pisalka) {
    Write-Host 'Bez pisalka ostalnoto nyama smisal.' -ForegroundColor Red
    exit 1
}

# Parviyat variant se sazdava zaedno s produkta (R40) i e bez osi. Tryabva mu
# sachetanie, inache matricata go broi za edinstven: zatova se CHETE i se
# PRENAPISVA s dvete osi.
$parviyat = ''
$otgovorVarianti = Zayavka ($api + '/api/products/' + $pisalka + '/variants') 'GET' $null $token

foreach ($red in @(Masiv $otgovorVarianti.Telo)) {
    if (-not $parviyat) { $parviyat = [string]$red.id }
}

if (-not $parviyat) {
    Write-Host ('       varianti -> ' + $otgovorVarianti.Kod + ' ' +
        $otgovorVarianti.Telo) -ForegroundColor DarkGray
}

if ($parviyat) {
    Zayavka ($api + '/api/variants/' + $parviyat) 'PUT' (Json @{
        sku    = $PREFIKS + '-CH-EF'
        price  = 130
        stock  = 5
        lowStockThreshold = 3
        isActive = $true
        axes   = @(
            @{ attributeId = $cvyat; attributeValueId = $cheren },
            @{ attributeId = $pero; attributeValueId = $ef }
        )
    }) $token | Out-Null
}

function SazdayVariant([string]$sku, [decimal]$cena, [int]$nalichnost, [string]$cvetStoynost, [string]$peroStoynost) {
    return Sazday ('/api/products/' + $pisalka + '/variants') @{
        sku               = $sku
        price             = $cena
        stock             = $nalichnost
        lowStockThreshold = 3
        isActive          = $true
        axes              = @(
            @{ attributeId = $cvyat; attributeValueId = $cvetStoynost },
            @{ attributeId = $pero; attributeValueId = $peroStoynost }
        )
    }
}

# Cheren + M e IZCHERPAN (0 broyki), a 'sin + M' ne sashtestvuva - tova e
# NEVAZMOZHNOTO sachetanie i tochno nego proveryava kriteriy 3.
$chernM = SazdayVariant ($PREFIKS + '-CH-M') 120 0 $cheren $m
$sinEf = SazdayVariant ($PREFIKS + '-SI-EF') 110 3 $sin $ef

Otchet '7. Trite varianta: naroden, izcherpan i vtori cvyat' `
    ($parviyat -and $chernM -and $sinEf) `
    ('parviyat: ' + $parviyat + ' cheren+M: ' + $chernM + ' sin+EF: ' + $sinEf)

# Istoriyata na cenata: PUT varhu cenata pishe red (Etap 5). Cenata pada ot
# 130 na 100, znachi nay-niskata ot poslednite 30 dni e 130 - tochno
# zachertanoto, koeto iska kriteriy 4.
if ($parviyat) {
    Zayavka ($api + '/api/variants/' + $parviyat) 'PUT' (Json @{
        sku    = $PREFIKS + '-CH-EF'
        price  = 100
        stock  = 5
        lowStockThreshold = 3
        isActive = $true
        axes   = @(
            @{ attributeId = $cvyat; attributeValueId = $cheren },
            @{ attributeId = $pero; attributeValueId = $ef }
        )
    }) $token | Out-Null
}

$istoriya = @(Spisak ('/api/variants/' + $parviyat + '/price-history'))

Otchet '8. Promyanata na cenata pishe red v istoriyata' ($istoriya.Count -ge 1) `
    ('redove: ' + $istoriya.Count)

# Galeriyata: tri snimki s tri roli. Glavnata e VTORA po podredba - tochno
# taka proverkata na `GalleryRules.Podredi` ima kakvo da podrezhda.
Zayavka ($api + '/api/products/' + $pisalka + '/images') 'PUT' (Json @{
    images = @(
        @{ id = $null; mediaAssetId = $snimkaMashtab; role = 'Scale'; altText = 'Mashtab'; sortOrder = 0 },
        @{ id = $null; mediaAssetId = $snimkaGlavna; role = 'Main'; altText = 'Glavna'; sortOrder = 1 },
        @{ id = $null; mediaAssetId = $snimkaDetayl; role = $null; altText = 'Detayl'; sortOrder = 2 }
    )
}) $token | Out-Null

# Specifikaciite: dva akcenta (material i dalzhina) i edin obiknoven red
# (peroto). Kriteriy 6 iska akcentite da sa mezhdu 2 i 6.
$specifikacii = Zayavka ($api + '/api/products/' + $pisalka + '/specs') 'PUT' (Json @{
    specs = @(
        @{ attributeId = $material; attributeValueId = $mesing; rawValue = $null; isHighlight = $true },
        @{ attributeId = $dalzhina; attributeValueId = $null; rawValue = '139'; isHighlight = $true },
        @{ attributeId = $pero; attributeValueId = $ef; rawValue = $null; isHighlight = $false }
    )
}) $token

Otchet '9. Specifikaciite se zapisvat s dva akcenta' ($specifikacii.Kod -eq 200) `
    ('kod: ' + $specifikacii.Kod + ' ' + (Kod $specifikacii.Telo))

$publikuvana = Publikuvay $pisalka ($PREFIKS + '-pisalka')

Otchet '10. Pisalkata se publikuva' $publikuvana

# Konsumativat (tip C) i aksesoarat (tip E): kriteriy 12 iska konsumativat da
# NE pokazva gravirane, no da pokazva 'podhodyashto za'.
$patron = SazdayProdukt $IME_PATRON ($PREFIKS + '-patronche') 'Consumable' 9 40 ($PREFIKS + '-PATRON')
$kalaf = SazdayProdukt $IME_KALAF ($PREFIKS + '-kalaf') 'Accessory' 29 7 ($PREFIKS + '-KALAF')

foreach ($drug in @($patron, $kalaf)) {
    if (-not $drug) { continue }

    Zayavka ($api + '/api/products/' + $drug + '/images') 'PUT' (Json @{
        images = @(@{ id = $null; mediaAssetId = $snimkaGlavna; role = 'Main'; altText = 'Glavna' })
    }) $token | Out-Null
}

# Savmestimostta se pishe VEDNAZH, ot stranicata na pisalkata (R44), i se
# chete ot DVETE strani - tochno tova e kriteriy 10.
$savmestimost = Zayavka ($api + '/api/products/' + $pisalka + '/compatibility') 'PUT' (Json @{
    fitsOn      = @()
    consumables = @($patron, $kalaf)
}) $token

$patronOk = $patron -and (Publikuvay $patron ($PREFIKS + '-patronche'))
$kalafOk = $kalaf -and (Publikuvay $kalaf ($PREFIKS + '-kalaf'))

Otchet '11. Konsumativat i aksesoarat se sazdavat, svarzvat i publikuvat' `
    ($patronOk -and $kalafOk -and $savmestimost.Kod -eq 200) `
    ('savmestimost: ' + $savmestimost.Kod + ' patron: ' + $patronOk + ' kalaf: ' + $kalafOk)

# Svaleniyat produkt: publikuva se i posle se skriva. Kriteriy 8 iska 410 sas
# STRANICA, a ne 404 - svaleniyat produkt e sashtestvuval i vrazkite kam nego
# sa po chuzhdi stranici.
$svalen = SazdayProdukt $IME_SVALEN ($PREFIKS + '-svalen') 'Instrument' 80 2 ($PREFIKS + '-SVALEN')

if ($svalen) {
    Zayavka ($api + '/api/products/' + $svalen + '/images') 'PUT' (Json @{
        images = @(@{ id = $null; mediaAssetId = $snimkaGlavna; role = 'Main'; altText = 'Glavna' })
    }) $token | Out-Null

    Publikuvay $svalen ($PREFIKS + '-svalen') | Out-Null

    Zayavka ($api + '/api/products/' + $svalen + '/unpublish') 'POST' $null $token | Out-Null
}

$svalenRed = (Obekt (Zayavka ($api + '/api/products/' + $svalen) 'GET' $null $token).Telo)

Otchet '12. Svaleniyat produkt e v sastoyanie Hidden' `
    ($svalenRed -and $svalenRed.status -eq 'Hidden') `
    ('sastoyanie: ' + $(if ($svalenRed) { $svalenRed.status } else { 'nyama' }))

# --- Produktovata stranica ----------------------------------------------
# Ottuk natatak vsichko e PUBLICHNO: bez token, kakto go vizhda posetitelyat.

$otgovorStranica = Zayavka ($api + '/api/catalog/product/' + $PREFIKS + '-pisalka')
$stranica = Obekt $otgovorStranica.Telo

Otchet '13. Stranicata na pisalkata se vzima s EDNA zayavka (R74)' `
    ($otgovorStranica.Kod -eq 200 -and $stranica -and $stranica.name -eq $IME_PISALKA) `
    ('kod: ' + $otgovorStranica.Kod)

if ($otgovorStranica.Kod -ne 200) {
    Write-Host 'Bez stranica ostalnite proverki nyamat smisal.' -ForegroundColor Red
    Get-Process -Name Pero.Api -ErrorAction SilentlyContinue | Stop-Process -Force
    exit 1
}

# --- Kriteriy 1: dve grupi butoni, a ne shest produkta -------------------

$osCvyat = Osta $stranica ($PREFIKS + '-cvyat')
$osPero = Osta $stranica ($PREFIKS + '-pero')

Otchet '14. Kriteriy 1: dve osi, a ne shest produkta' `
    (@($stranica.axes).Count -eq 2 -and $null -ne $osCvyat -and $null -ne $osPero) `
    ('osi: ' + @($stranica.axes).Count)

Otchet '15. Osta nosi pomoshtniya si tekst (R31, R81)' `
    ($osCvyat -and $osCvyat.helpText -eq $POMOSHT) `
    ('pomosht: ' + $(if ($osCvyat) { $osCvyat.helpText } else { 'nyama os' }))

Otchet '16. Osta nosi vida si, za da se narisuvat mostri (Swatch)' `
    ($osCvyat -and $osCvyat.kind -eq 'Swatch' -and $osPero -and $osPero.kind -eq 'Select') `
    ('cvyat: ' + $(if ($osCvyat) { $osCvyat.kind } else { '' }) + ' pero: ' + $(if ($osPero) { $osPero.kind } else { '' }))

$mostra = Stoynostta $osCvyat $IME_CHEREN

Otchet '17. Mostrata nosi cveta si' ($mostra -and $mostra.swatchHex -eq '#141413') `
    ('hex: ' + $(if ($mostra) { $mostra.swatchHex } else { 'nyama' }))

# --- Kriteriy 2: izborat smenya cenata, nomera i nalichnostta ------------

$variantPodrazbirane = $stranica.variant

Otchet '18. Variantat po podrazbirane e parviyat NALICHEN, ne kakavto baza varne' `
    ($variantPodrazbirane -and $variantPodrazbirane.sku -eq ($PREFIKS + '-CH-EF') -and
        [decimal]$variantPodrazbirane.price -eq 100) `
    ('sku: ' + $(if ($variantPodrazbirane) { $variantPodrazbirane.sku } else { 'nyama' }) +
        ' cena: ' + $(if ($variantPodrazbirane) { $variantPodrazbirane.price } else { '' }))

$drugiyat = Obekt (Zayavka ($api + '/api/catalog/product/' + $PREFIKS + '-pisalka?variant=' +
    $PREFIKS + '-SI-EF')).Telo

Otchet '19. Kriteriy 2: ?variant= smenya cenata, nomera i nalichnostta' `
    ($drugiyat -and $drugiyat.variant.sku -eq ($PREFIKS + '-SI-EF') -and
        [decimal]$drugiyat.variant.price -eq 110 -and [int]$drugiyat.variant.stock -eq 3) `
    ('sku: ' + $(if ($drugiyat) { $drugiyat.variant.sku } else { 'nyama' }) +
        ' cena: ' + $(if ($drugiyat) { $drugiyat.variant.price } else { '' }))

Otchet '20. Izborat se otrazyava v selektora (selected)' `
    ($drugiyat -and (Stoynostta (Osta $drugiyat ($PREFIKS + '-cvyat')) $IME_SIN).selected -eq $true) `
    ''

# Nepoznat nomer NE e otkaz: stara vrazka kam izvaden variant ne biva da e
# zadanen kray, a se prenebregva.
$izmislen = Zayavka ($api + '/api/catalog/product/' + $PREFIKS + '-pisalka?variant=nyama-takav')

Otchet '21. Nepoznat nomer na variant se prenebregva, a ne otkazva' `
    ($izmislen.Kod -eq 200 -and (Obekt $izmislen.Telo).variant.sku -eq ($PREFIKS + '-CH-EF')) `
    ('kod: ' + $izmislen.Kod)

# Nalichnostta pod praga e 'posledni broyki' (lowStock), a ne prosto 'ima'.
Otchet '22. Nalichnostta pod praga se otbelyazva otdelno' `
    ($drugiyat -and $drugiyat.variant.inStock -eq $true -and $drugiyat.variant.lowStock -eq $true) `
    ('inStock: ' + $(if ($drugiyat) { $drugiyat.variant.inStock } else { '' }) +
        ' lowStock: ' + $(if ($drugiyat) { $drugiyat.variant.lowStock } else { '' }))

# --- Kriteriy 3: nevazmozhnoto sachetanie --------------------------------
# Tri sastoyaniya, ne dve: 'nalichno', 'izcherpano' i 'nevazmozhno' (R76).
# Pri izbran CHEREN, 'M' e IZCHERPANO (variantat sashtestvuva, no e 0 broyki).

$priCheren = Obekt (Zayavka ($api + '/api/catalog/product/' + $PREFIKS + '-pisalka?variant=' +
    $PREFIKS + '-CH-EF')).Telo

$mPriCheren = Stoynostta (Osta $priCheren ($PREFIKS + '-pero')) 'M'

Otchet '23. Izcherpanoto sachetanie e OutOfStock, a ne nevazmozhno' `
    ($mPriCheren -and $mPriCheren.state -eq 'OutOfStock') `
    ('sastoyanie: ' + $(if ($mPriCheren) { $mPriCheren.state } else { 'nyama' }))

# Pri izbran SIN, 'M' e NEVAZMOZHNO: variant 'sin + M' nyama.
$priSin = Obekt (Zayavka ($api + '/api/catalog/product/' + $PREFIKS + '-pisalka?variant=' +
    $PREFIKS + '-SI-EF')).Telo

$mPriSin = Stoynostta (Osta $priSin ($PREFIKS + '-pero')) 'M'

Otchet '24. Kriteriy 3: nevazmozhnoto sachetanie e Impossible i e VIDIMO' `
    ($mPriSin -and $mPriSin.state -eq 'Impossible') `
    ('sastoyanie: ' + $(if ($mPriSin) { $mPriSin.state } else { 'nyama' }))

# Nevazmozhnata stoynost nikade ne vodi (R76). Inache Razor ya risuva kato
# neaktiven nadpis, a Reakt i dava vrazka - i dvete rendiraniya pokazvat
# razlichno, s koeto kriteriy 7 pada zaradi edno pole.
Otchet '25. Nevazmozhnata stoynost nyama nomer na variant (nikade ne vodi)' `
    ($mPriSin -and $null -eq $mPriSin.variantSku) `
    ('sku: ' + $(if ($mPriSin) { $mPriSin.variantSku } else { 'nyama' }))

Otchet '26. Vazmozhnata stoynost nosi nomera na varianta, kam koyto vodi (R75)' `
    ($mPriCheren -and $mPriCheren.variantSku -eq ($PREFIKS + '-CH-M')) `
    ('sku: ' + $(if ($mPriCheren) { $mPriCheren.variantSku } else { 'nyama' }))

# --- Kriteriy 4: zachertanata cena ---------------------------------------

Otchet '27. Kriteriy 4: zachertanata cena e nay-niskata ot poslednite 30 dni' `
    ($variantPodrazbirane -and [decimal]$variantPodrazbirane.referencePrice -eq 130) `
    ('referentna: ' + $(if ($variantPodrazbirane) { $variantPodrazbirane.referencePrice } else { 'nyama' }))

Otchet '28. Procentat se smyata ot zachertanata, ne ot izmislena cena' `
    ($variantPodrazbirane -and [int]$variantPodrazbirane.discountPercent -eq 23) `
    ('procent: ' + $(if ($variantPodrazbirane) { $variantPodrazbirane.discountPercent } else { '' }))

# R48: dvoyno oboznachavane za VSYAKO pokazvane na cena.
Otchet '29. Cenata idva i v dvete valuti (R48)' `
    ($variantPodrazbirane -and [decimal]$variantPodrazbirane.priceBgn -gt [decimal]$variantPodrazbirane.price) `
    ('evro: ' + $(if ($variantPodrazbirane) { $variantPodrazbirane.price } else { '' }) +
        ' leva: ' + $(if ($variantPodrazbirane) { $variantPodrazbirane.priceBgn } else { '' }))

# Variant BEZ istoriya nyama zachertano - i tova e razlichno ot 'nyama
# namalenie'. Siniyat variant ne e pipan po cena.
Otchet '30. Variant bez istoriya nyama zachertana cena' `
    ($drugiyat -and $null -eq $drugiyat.variant.referencePrice) `
    ('referentna: ' + $(if ($drugiyat) { $drugiyat.variant.referencePrice } else { 'nyama' }))

# --- Kriteriy 5: galeriyata ----------------------------------------------

$galeriya = @($stranica.gallery)

Otchet '31. Kriteriy 5: galeriyata nosi vsichki tri snimki' ($galeriya.Count -eq 3) `
    ('snimki: ' + $galeriya.Count)

# Glavnata e parva, makar da e zapisana vtora: `GalleryRules.Podredi` podrezhda
# po rolya, ne po reda na vavezhdane.
Otchet '32. Glavnata snimka e parva, nezavisimo kak e zapisana' `
    ($galeriya.Count -eq 3 -and $galeriya[0].role -eq 'Main') `
    ('parva rolya: ' + $(if ($galeriya.Count) { $galeriya[0].role } else { 'nyama' }))

Otchet '33. Aktivnata snimka e posochena otdelno' `
    ($galeriya.Count -eq 3 -and $stranica.activeImageId -eq $galeriya[0].id) ''

Otchet '34. Vsyaka snimka nosi alternativen tekst (dostapnost)' `
    ($galeriya.Count -eq 3 -and -not ($galeriya | Where-Object { -not $_.alt })) `
    ('bez alt: ' + @($galeriya | Where-Object { -not $_.alt }).Count)

# --- Kriteriy 6: specifikaciite -------------------------------------------

$akcenti = @($stranica.highlights)
$grupi = @($stranica.specs)

Otchet '35. Kriteriy 6: akcentite sa mezhdu 2 i 6' `
    ($akcenti.Count -ge 2 -and $akcenti.Count -le 6) ('akcenti: ' + $akcenti.Count)

Otchet '36. Akcentite sa promotirani SPECIFIKACII, a ne otdelen zapis (R80)' `
    ($akcenti.Count -ge 2 -and -not ($akcenti | Where-Object { $_.isHighlight -ne $true })) ''

$grupaObshti = $grupi | Where-Object { $_.name -eq $IME_GRUPA }

Otchet '37. Specifikaciite sa tablica, podredena po grupi' `
    ($grupi.Count -ge 1 -and $null -ne $grupaObshti) `
    ('grupi: ' + (($grupi | ForEach-Object { $_.name }) -join ', '))

# Edinicata viza kam stoynostta: '139 mm', ne '139'.
$redDalzhina = $null

foreach ($grupaRed in $grupi) {
    foreach ($red in @($grupaRed.rows)) {
        if ($red.label -eq $IME_DALZHINA) { $redDalzhina = $red }
    }
}

Otchet '38. Chislovata stoynost nosi edinicata si' `
    ($redDalzhina -and $redDalzhina.value -eq '139 mm') `
    ('stoynost: ' + $(if ($redDalzhina) { $redDalzhina.value } else { 'nyama red' }))

# --- Kriteriy 12: matricata 11.3 ------------------------------------------
# Nabroyavat se samo sekciite, koito MOGAT da otpadnat: galeriyata, cenata i
# proizvoditelyat gi ima vinagi, i izbroyavane na neshto bez pravilo e samo
# vtori spisak za poddarzhane. Sekciite ne sa precenka na ekrana, a se smyatat
# ot `ProductSections`.

$sekcii = @($stranica.sections)

Otchet '39. Sekciite idvat ot sarvara, a ne ot ekrana (matrica 11.3)' `
    ($sekcii -contains 'Variants' -and $sekcii -contains 'Highlights' -and
        $sekcii -contains 'ChoiceHelp' -and $sekcii -contains 'Compatible') `
    ('sekcii: ' + ($sekcii -join ', '))

Otchet '40. Pisalkata pokazva gravirane' `
    ($sekcii -contains 'Engraving' -and $null -ne $stranica.engraving -and
        [int]$stranica.engraving.maxChars -eq 26) `
    ('gravirane: ' + $(if ($stranica.engraving) { $stranica.engraving.maxChars } else { 'nyama' }))

$patronStranica = Obekt (Zayavka ($api + '/api/catalog/product/' + $PREFIKS + '-patronche')).Telo
$patronSekcii = @($patronStranica.sections)

Otchet '41. Kriteriy 12: konsumativat NE pokazva gravirane' `
    ($patronStranica -and -not ($patronSekcii -contains 'Engraving') -and
        $null -eq $patronStranica.engraving) `
    ('sekcii: ' + ($patronSekcii -join ', '))

Otchet '42. Kriteriy 12: konsumativat pokazva podhodyashto za' `
    ($patronSekcii -contains 'FitsWith' -and @($patronStranica.fitsWith).Count -ge 1) `
    ('podhodyashto za: ' + @($patronStranica.fitsWith).Count)

# --- Kriteriy 10: savmestimostta v dvete posoki ---------------------------

Otchet '43. Kriteriy 10: pisalkata vizhda konsumativite si' `
    (@($stranica.compatible).Count -eq 2) ('savmestimi: ' + @($stranica.compatible).Count)

Otchet '44. Kriteriy 10: konsumativat vizhda pisalkata, bez da e pisan ot negova strana' `
    (@($patronStranica.fitsWith | Where-Object { $_.slug -eq ($PREFIKS + '-pisalka') }).Count -eq 1) ''

# --- Pravnoto sadarzhanie i alternativite ---------------------------------

Otchet '45. Pravnite danni sa na stranicata (chl. 19, Reglament 2023/988)' `
    ($stranica.legal -and $stranica.legal.manufacturerName -eq ('Manufacturer ' + $PREFIKS) -and
        $stranica.legal.safetyWarnings -eq $BEZOPASNOST) `
    ('proizvoditel: ' + $(if ($stranica.legal) { $stranica.legal.manufacturerName } else { 'nyama' }))

# R82: alternativite sa po blizost na cenata, ne po azbuka. Svaleniyat produkt
# NE biva da e sred tyah.
$alternativi = @($stranica.alternatives)

Otchet '46. Alternativite ne sadarzhat svaleniya produkt' `
    (-not ($alternativi | Where-Object { $_.slug -eq ($PREFIKS + '-svalen') })) `
    ('alternativi: ' + (($alternativi | ForEach-Object { $_.slug }) -join ', '))

Otchet '47. Trohite vodyat ot nachaloto do produkta' `
    (@($stranica.breadcrumbs).Count -ge 1) ('trohi: ' + @($stranica.breadcrumbs).Count)

Otchet '48. Markata i seriyata nosyat vrazkite si (kriteriy 11)' `
    ($stranica.brandUrl -and $stranica.seriesUrl -and
        $stranica.seriesUrl.Contains($PREFIKS + '-seriya')) `
    ('marka: ' + $stranica.brandUrl + ' seriya: ' + $stranica.seriesUrl)

# --- Kriteriy 8: 410 i 404 -----------------------------------------------

$svalenOtgovor = Zayavka ($api + '/api/catalog/product/' + $PREFIKS + '-svalen')

Otchet '49. Kriteriy 8: svaleniyat produkt varshta 410, a ne 404' `
    ($svalenOtgovor.Kod -eq 410 -and (Kod $svalenOtgovor.Telo) -eq 'catalog.product_withdrawn') `
    ('kod: ' + $svalenOtgovor.Kod + ' ' + (Kod $svalenOtgovor.Telo))

$izmislenProdukt = Zayavka ($api + '/api/catalog/product/' + $PREFIKS + '-nyama-takav')

Otchet '50. Kriteriy 8: nepoznatiyat adres varshta 404' ($izmislenProdukt.Kod -eq 404) `
    ('kod: ' + $izmislenProdukt.Kod)

# Chernovata NE e otkaz: redaktorat tryabva da ya vidi, predi da ya publikuva
# (sashtoto pravilo kato v Etap 6). No tya nosi `noindex` - inache nepublikuvan
# produkt vliza v indeksa na Google.
$chernova = SazdayProdukt ($IME_SVALEN + ' 2') ($PREFIKS + '-chernova') 'Instrument' 50 1 ($PREFIKS + '-CHERNOVA')

$chernovaOtgovor = Zayavka ($api + '/api/catalog/product/' + $PREFIKS + '-chernova')

Otchet '51. Chernovata se otvarya i se otbelyazva kato chernova' `
    ($chernovaOtgovor.Kod -eq 200 -and (Obekt $chernovaOtgovor.Telo).isDraft -eq $true) `
    ('kod: ' + $chernovaOtgovor.Kod + ' isDraft: ' + (Obekt $chernovaOtgovor.Telo).isDraft)

$chernovaHtml = (Zayavka ($api + '/produkt/' + $PREFIKS + '-chernova') 'GET' $null $null 'text/html').Telo

Otchet '51a. Chernovata nosi noindex, a ne nastroykata po adres' `
    ($chernovaHtml.Contains('noindex')) ''

# --- Kriteriy 11: obhvatite ----------------------------------------------
# Marka, seriya i tag minavat prez SASHTIYA spisak kato kategoriyata (R83):
# smenya se samo osnovata i glavata.

$markaSpisak = Zayavka ($api + '/api/catalog/brand/' + $PREFIKS + '-marka')
$markaStranica = Obekt $markaSpisak.Telo

Otchet '52. Kriteriy 11: stranicata na markata e spisak sas sashtite filtri' `
    ($markaSpisak.Kod -eq 200 -and @($markaStranica.items).Count -ge 3 -and
        @($markaStranica.facets).Count -ge 1) `
    ('karti: ' + @($markaStranica.items).Count + ' faseti: ' + @($markaStranica.facets).Count)

$seriyaSpisak = Zayavka ($api + '/api/catalog/brand/' + $PREFIKS + '-marka/' + $PREFIKS + '-seriya')
$seriyaStranica = Obekt $seriyaSpisak.Telo

Otchet '53. Kriteriy 11: stranicata na seriyata e sashtiyat spisak' `
    ($seriyaSpisak.Kod -eq 200 -and @($seriyaStranica.items).Count -ge 3) `
    ('karti: ' + @($seriyaStranica.items).Count)

$tagSpisak = Zayavka ($api + '/api/catalog/tag/povod/' + $PREFIKS + '-podarak')
$tagStranica = Obekt $tagSpisak.Telo

Otchet '54. Kriteriy 11: stranicata na taga e sashtiyat spisak' `
    ($tagSpisak.Kod -eq 200 -and @($tagStranica.items).Count -eq 1) `
    ('karti: ' + @($tagStranica.items).Count)

$izmislenObhvat = Zayavka ($api + '/api/catalog/brand/' + $PREFIKS + '-nyama-takava')

Otchet '55. Nepoznatiyat obhvat varshta 404 s nareden kod' `
    ($izmislenObhvat.Kod -eq 404 -and (Kod $izmislenObhvat.Telo) -eq 'catalog.scope_not_found') `
    ('kod: ' + $izmislenObhvat.Kod + ' ' + (Kod $izmislenObhvat.Telo))

# Kartata nosi mostrite si (R66) - inache spisakat na markata ne pokazva
# cvetovete, koito kategoriyniyat pokazva.
$kartaPisalka = @($markaStranica.items) | Where-Object { $_.slug -eq ($PREFIKS + '-pisalka') }

Otchet '56. Kartata v obhvata nosi mostrite si' `
    ($kartaPisalka -and @($kartaPisalka.swatches).Count -ge 2) `
    ('mostri: ' + @($kartaPisalka.swatches).Count)

# --- Kriteriy 7: stranicata BEZ JavaScript -------------------------------
# Tuk se chete HTML, a ne JSON - tochno kakvoto vizhda robotat i posetitelyat
# bez JavaScript (R1). Sarvarnoto rendirane ne e dublikat na Reakt: to e
# stranicata, a Reakt ya ozhivyava.

$html = (Zayavka ($api + '/produkt/' + $PREFIKS + '-pisalka') 'GET' $null $null 'text/html').Telo

Otchet '57. Kriteriy 7: HTML-at nosi imeto i markata' `
    ($html.Contains('<h1>' + $IME_PISALKA + '</h1>') -and $html.Contains('Marka ' + $PREFIKS)) ''

Otchet '58. Kriteriy 7: HTML-at nosi cenata v dvete valuti' `
    ($html.Contains('100,00') -and $html.Contains($LEVA)) ''

Otchet '59. Kriteriy 7: HTML-at nosi zachertanata cena i obyasnenieto i' `
    ($html.Contains('130,00') -and $html.Contains($TRIDESET_DNI)) ''

Otchet '60. Kriteriy 7: HTML-at nosi dvata selektora kato fieldset s legend' `
    ((Broy $html '<fieldset>') -ge 2 -and $html.Contains('<legend>' + $IME_CVYAT + '</legend>')) `
    ('fieldset: ' + (Broy $html '<fieldset>'))

Otchet '61. Kriteriy 7: HTML-at nosi galeriyata' `
    ((Broy $html 'Glavna') -ge 1 -and (Broy $html 'Detayl') -ge 1) ''

Otchet '62. Kriteriy 7: HTML-at nosi specifikaciite' `
    ($html.Contains($IME_MESING) -and $html.Contains('139 mm')) ''

Otchet '63. Kriteriy 7: HTML-at nosi pravnite danni' `
    ($html.Contains('Manufacturer ' + $PREFIKS) -and $html.Contains($BEZOPASNOST)) ''

Otchet '64. Kriteriy 7: HTML-at nosi savmestimite konsumativi' `
    ($html.Contains('/produkt/' + $PREFIKS + '-patronche')) ''

# Nevazmozhnoto sachetanie e VIDIMO i NEAKTIVNO i v HTML-a: posetitelyat bez
# JavaScript tryabva da vizhda, che takova sachetanie nyama (R76).
$sinHtml = (Zayavka ($api + '/produkt/' + $PREFIKS + '-pisalka?variant=' + $PREFIKS + '-SI-EF') `
    'GET' $null $null 'text/html').Telo

Otchet '65. Kriteriy 3 v HTML-a: nevazmozhnoto sachetanie e neaktivno' `
    ($sinHtml.Contains('aria-disabled="true"') -or $sinHtml.Contains('<span aria-disabled')) ''

Otchet '66. Smyanata na variant raboti i bez JavaScript (vrazki, ne butoni)' `
    ($sinHtml.Contains('110,00') -and $html.Contains('?variant=' + $PREFIKS + '-SI-EF')) ''

# --- Kriteriy 9: razmetkata ----------------------------------------------

# Tagat se tarsi bez tipa si NAROCHNO: Razor minava atributite na `<script>`
# prez HtmlEncoder, koyto kodira plyusa, i v izhoda stoi `application/ld&#x2B;json`.
# Validno e - brauzarat i validatorat chetat dekodiraniya atribut - no tarsene
# po surov niz `ld+json` ne go namira.
$razmetka = Mezhdu $html '<script type="application/ld' '</script>'

Otchet '67. Kriteriy 9: stranicata nosi razmetka Product' `
    ($razmetka.Length -gt 0 -and $html.Contains('"@type":"Product"')) `
    ('parviyat blok e dalag ' + $razmetka.Length + ' znaka')

Otchet '68. Kriteriy 9: pri diapazon razmetkata e AggregateOffer' `
    ($html.Contains('AggregateOffer') -and $html.Contains('"lowPrice"')) ''

Otchet '69. Razmetkata nosi valutata i nalichnostta' `
    ($html.Contains('"priceCurrency":"EUR"') -and $html.Contains('schema.org/InStock')) ''

Otchet '70. Razmetkata nosi marka i artikulen nomer' `
    ($html.Contains('"brand"') -and $html.Contains($PREFIKS + '-CH-EF')) ''

# --- Kriteriy 8 v HTML-a: 410 sas STRANICA --------------------------------

$svalenHtml = Zayavka ($api + '/produkt/' + $PREFIKS + '-svalen') 'GET' $null $null 'text/html'

Otchet '71. Kriteriy 8: svaleniyat produkt varshta 410 SAS stranica, ne prazno' `
    ($svalenHtml.Kod -eq 410 -and $svalenHtml.Telo.Length -gt 500 -and
        $svalenHtml.Telo.Contains('<h1>')) `
    ('kod: ' + $svalenHtml.Kod + ' dalzhina: ' + $svalenHtml.Telo.Length)

Otchet '72. Stranicata na 410 predlaga alternativi, a ne zadanen kray' `
    ($svalenHtml.Telo.Contains('/produkt/' + $PREFIKS + '-pisalka')) ''

# Obhvatite sashto se rendirat ot sarvara (kriteriy 11).
$markaHtml = (Zayavka ($api + '/marka/' + $PREFIKS + '-marka') 'GET' $null $null 'text/html').Telo

Otchet '73. Stranicata na markata se rendira i ot sarvara' `
    ($markaHtml.Contains('<ol id="spisak">') -and
        $markaHtml.Contains('/produkt/' + $PREFIKS + '-pisalka')) ''

$tagHtml = (Zayavka ($api + '/podaraci/povod/' + $PREFIKS + '-podarak') 'GET' $null $null 'text/html').Telo

Otchet '74. Stranicata na taga se rendira i ot sarvara' `
    ($tagHtml.Contains('<ol id="spisak">') -and
        $tagHtml.Contains('/produkt/' + $PREFIKS + '-pisalka')) ''

# Konsumativat bez gravirane - i v HTML-a. Matricata 11.3 e EDNA i sashta za
# JSON-a i za izgleda; dva prepisa na neya se razminavat.
$patronHtml = (Zayavka ($api + '/produkt/' + $PREFIKS + '-patronche') 'GET' $null $null 'text/html').Telo

Otchet '75. Kriteriy 12 v HTML-a: konsumativat nyama sekciya gravirane' `
    (-not $patronHtml.Contains('<legend>Gravirane</legend>') -and
        $patronHtml.Contains('/produkt/' + $PREFIKS + '-pisalka')) ''

# --- Pochistvane sled sebe si --------------------------------------------

Write-Host ''
Write-Host 'Pochistvane sled puska...' -ForegroundColor DarkGray
Pochisti

$ostanali = New-Object System.Collections.Generic.List[string]

foreach ($red in @(Spisak ('/api/products?search=' + $PREFIKS + '&pageSize=100'))) {
    $ostanali.Add('produkt ' + $red.slug)
}

foreach ($red in @(Spisak ('/api/attributes?search=' + $PREFIKS + '&pageSize=100'))) {
    $ostanali.Add('atribut ' + $red.slug)
}

foreach ($red in @(Spisak ('/api/tags?search=' + $PREFIKS + '&pageSize=100'))) {
    $ostanali.Add('tag ' + $red.slug)
}

foreach ($red in @(Spisak ('/api/brands?search=' + $PREFIKS + '&pageSize=100'))) {
    $ostanali.Add('marka ' + $red.slug)

    # Seriite se broyat PRES markata: te nyamat svoy spisak sas tarsene, i
    # tochno zatova edna neiztrita seriya ostana nevidima za proverka 76, a
    # markata pod neya - neiztriema.
    foreach ($seriya in @(Spisak ('/api/brands/' + $red.id + '/series'))) {
        $ostanali.Add('seriya ' + $seriya.slug)
    }
}

foreach ($vazel in @(RazganatoDarvo (Spisak '/api/categories'))) {
    if ($vazel.slug -like ($PREFIKS + '*')) { $ostanali.Add('kategoriya ' + $vazel.slug) }
}

foreach ($red in @(Spisak ('/api/attribute-groups'))) {
    if ($red.name -like ('*' + $PREFIKS + '*')) { $ostanali.Add('grupa ' + $red.name) }
}

Otchet '76. Skriptat se chisti sled sebe si' ($ostanali.Count -eq 0) `
    ('ostatatsi: ' + $(if ($ostanali.Count -eq 0) { '0' } else { $ostanali -join ', ' }))

# --- Dokumentaciyata ----------------------------------------------------

$dokumenti = @(
    [pscustomobject]@{ Pat = 'docs\api.md'; Dumi = @('/api/catalog/product') },
    [pscustomobject]@{ Pat = 'docs\dnevnik.md'; Dumi = @('8.10', 'ProductPageService') },
    [pscustomobject]@{ Pat = 'docs\plan.md'; Dumi = @('etap-08-produkt') }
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

Otchet '77. Dokumentaciyata e dopalnena za Etap 8' ($lipsvashti.Count -eq 0) `
    ($lipsvashti -join '; ')

# Samiyat skript tryabva da e chista latinica: PowerShell 5.1 chete `.ps1` sas
# sistemnata kodova stranica, a ne UTF-8. Proverkata e za SEBE SI - inache
# kirilica, napisana direktno, stiga do API-to razvalena i greshkata izliza
# kato "ne namira produkta", a ne kato "skriptat e s losha kodirovka".
$az = Tekst 'tools\proverka-etap-08.ps1'
$neLatinica = [regex]::Matches($az, '[^\u0000-\u007F]')

Otchet '78. Skriptat e chista latinica (kirilicata se sglobyava ot kodove)' `
    ($neLatinica.Count -eq 0) ('ne-ASCII simvoli: ' + $neLatinica.Count)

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
