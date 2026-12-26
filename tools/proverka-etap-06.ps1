# Pushta se ot korena na hranilishteto:  .\tools\proverka-etap-06.ps1
# Predi tova tryabva da varvi API-to:    .\tools\start.ps1
#
# Saobshteniyata sa na latinica narochno: Windows PowerShell 5.1 chete .ps1
# sas sistemnata kodova stranica i kirilica v niz bez BOM chupi razbora.
# Imenata na kirilica se sglobyavat ot kodove s funkciyata Duma.
#
# Skriptat PIPA SEO nastroykite (shablon, robots.txt, kanonichen proizhod) i
# gi varshta kakto sa bili NAKRAYA. Ako pusk padne po sredata, nastroykite
# ostavat promeneni - togava se pushta pak ili se opravyat ot ekrana.
#
# Kray na proverkite po HTTP skriptat SPIRA Pero.Api: inache bildat pada s
# MSB3027, zashtoto varvyashtiyat process darzhi DLL-ite.
#
# Vsichko, koeto skriptat sazdava, nosi `p06` v imeto ili v adresa.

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
        MaximumRedirection = 0
        ErrorAction     = 'Stop'
    }

    if ($telo) {
        # UTF-8 bayt po bayt. Inache PowerShell 5.1 prekodira niza sas
        # sistemnata kodova stranica i kirilicata stiga do servara razvalena.
        $parametri['Body'] = [Text.Encoding]::UTF8.GetBytes($telo)
        $parametri['ContentType'] = 'application/json; charset=utf-8'
    }

    try {
        $o = Invoke-WebRequest @parametri

        return [pscustomobject]@{
            Kod     = [int]$o.StatusCode
            Telo    = [string]$o.Content
            Adres   = [string]$o.Headers['Location']
        }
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

            $kam = ''

            try { $kam = [string]$otg.Headers['Location'] }
            catch { }

            return [pscustomobject]@{ Kod = [int]$otg.StatusCode; Telo = $tyalo; Adres = $kam }
        }

        return [pscustomobject]@{ Kod = 0; Telo = $_.Exception.Message; Adres = '' }
    }
}

# Prenasochvaniyata se chetat s HttpWebRequest, a ne s Invoke-WebRequest:
# `-MaximumRedirection 0` zaedno s `-ErrorAction Stop` hvarlya
# InvalidOperationException, v koyto Exception.Response e NULL - nyama kak
# da se prochete nito kodat, nito Location. Provereno empirichno: sashtata
# zayavka prez HttpWebRequest s AllowAutoRedirect = false dava 301 i adresa.
function Prenasochvane([string]$adres) {
    $zayavka = [Net.HttpWebRequest]::Create($adres)
    $zayavka.AllowAutoRedirect = $false
    $zayavka.Method = 'GET'
    $zayavka.Timeout = 60000

    $otgovor = $null

    try { $otgovor = $zayavka.GetResponse() }
    catch { $otgovor = $_.Exception.Response }

    if ($null -eq $otgovor) { return [pscustomobject]@{ Kod = 0; Adres = '' } }

    $kod = [int]$otgovor.StatusCode
    $kam = [string]$otgovor.Headers['Location']

    $otgovor.Close()

    return [pscustomobject]@{ Kod = $kod; Adres = $kam }
}

function Kod([string]$tyalo) {
    if ([string]::IsNullOrWhiteSpace($tyalo)) { return '' }

    try { return [string](($tyalo | ConvertFrom-Json).code) }
    catch { return '' }
}

# ConvertFrom-Json v PowerShell 5.1 vrashta celiya JSON masiv kato EDIN obekt
# (PowerShell 7 go enumerira). Zatova `@($telo | ConvertFrom-Json)` dava
# ednoelementen masiv, V KOYTO stoi masivat: `.Count` kazva 1 za shest reda,
# a `[0]` e celiyat masiv. Kastat kam [object[]] vrashta istinskiya broy.
# Namereno pri parviya pusk na proverkata za Etap 5 - chetiri padaniya ot edna
# prichina, i tri proverki, koito dotogava sa minavali po sluchaynost.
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

# Tekstat mezhdu dva markera. Glavata na stranicata se chete taka, a ne s
# razbor na HTML: tarsim tochno edna stoynost i tya e na edin red.
function Mezhdu([string]$tyalo, [string]$ot, [string]$do) {
    if ([string]::IsNullOrEmpty($tyalo)) { return '' }

    $i = $tyalo.IndexOf($ot)
    if ($i -lt 0) { return '' }

    $i += $ot.Length
    $j = $tyalo.IndexOf($do, $i)
    if ($j -lt 0) { return '' }

    return $tyalo.Substring($i, $j - $i)
}

function Zaglavie([string]$html) { return Mezhdu $html '<title>' '</title>' }

function Robots([string]$html) {
    return Mezhdu $html '<meta name="robots" content="' '"'
}

function Kanonichen([string]$html) {
    return Mezhdu $html '<link rel="canonical" href="' '"'
}

# Kachvane na snimka: multipart, sglobeno na rika. Invoke-WebRequest -Form
# go nyama v PowerShell 5.1, a publikuvaneto iska istinski zapis v
# bibliotekata (edno ot usloviyata po R42).
function KachiSnimka([string]$token) {
    Add-Type -AssemblyName System.Drawing

    $risunka = New-Object System.Drawing.Bitmap 1200, 1200
    $platno = [System.Drawing.Graphics]::FromImage($risunka)

    # Razlichen cvyat pri vsyako izvikvane: bibliotekata deduplicira po hesh.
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
        + 'Content-Disposition: form-data; name="file"; filename="p06.png"' + $nl `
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
Write-Host 'Etap 6 - SEO nastroyki' -ForegroundColor Cyan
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

function Token([string]$imeyl) {
    $vhod = Vhod $imeyl

    if ($vhod.Kod -eq 200) { return [string](($vhod.Telo | ConvertFrom-Json).accessToken) }

    return ''
}

# Administrator, zashtoto SEO nastroykite sa pod politika `Admin` (kriteriy
# 10). Upravitelyat i redaktorat trybvat za proverkite za otkaz.
$token = Token 'admin@pero.bg'
$tokenUpravitel = Token 'upravitel@pero.bg'
$tokenRedaktor = Token 'redaktor@pero.bg'

if (-not $token) {
    Write-Host 'Vhodat kato administrator ne stana - ostalnite proverki nyama kak da varvyat.' -ForegroundColor Red
    exit 1
}

# --- Imena na kirilica --------------------------------------------------
# Sglobyavat se ot kodove: samiyat skript ostava chista ASCII, a dannite,
# koito stigat do API-to, sa na kirilica - tochno kakvoto magazinat pishe.

$IME_PISALKI = Duma @(0x041F, 0x0438, 0x0441, 0x0430, 0x043B, 0x043A, 0x0438, 0x0020, 0x0070, 0x0030, 0x0036)
$IME_S_PERO = Duma @(0x0421, 0x0020, 0x043F, 0x0435, 0x0440, 0x043E, 0x0020, 0x0070, 0x0030, 0x0036)
$IME_MARKA = Duma @(0x041C, 0x0430, 0x0440, 0x043A, 0x0430, 0x0020, 0x0070, 0x0030, 0x0036)
$IME_PRODUKT = Duma @(0x041F, 0x0438, 0x0441, 0x0430, 0x043B, 0x043A, 0x0430, 0x0020, 0x0070, 0x0030, 0x0036)
$IME_CHERNOVA = Duma @(0x0427, 0x0435, 0x0440, 0x043D, 0x043E, 0x0432, 0x0430, 0x0020, 0x0070, 0x0030, 0x0036)
$IME_SKRITA = Duma @(0x0421, 0x043A, 0x0440, 0x0438, 0x0442, 0x0430, 0x0020, 0x0070, 0x0030, 0x0036)
$SVOE_ZAGLAVIE = Duma @(0x0421, 0x0432, 0x043E, 0x0435, 0x0442, 0x043E, 0x0020, 0x0437, 0x0430, 0x0433, 0x043B, 0x0430, 0x0432, 0x0438, 0x0435, 0x0020, 0x0070, 0x0030, 0x0036)
$KRATKO = Duma @(0x041F, 0x0438, 0x0441, 0x0430, 0x043B, 0x043A, 0x0430, 0x0020, 0x0441, 0x044A, 0x0441, 0x0020, 0x0437, 0x043B, 0x0430, 0x0442, 0x043D, 0x043E, 0x0020, 0x043F, 0x0435, 0x0440, 0x043E, 0x002E)
$PALNO = Duma @(0x003C, 0x0070, 0x003E, 0x041E, 0x043F, 0x0438, 0x0441, 0x0430, 0x043D, 0x0438, 0x0435, 0x002E, 0x003C, 0x002F, 0x0070, 0x003E)

$PREFIKS = 'p06'

# --- Pochistvane --------------------------------------------------------

# Dve zasadi na PowerShell 5.1 v edin red kod. Parvo: `$razbrano.items`
# varhu MASIV ne vrashta null, a parametriziranoto svoystvo `Item` na samia
# masiv - tova e istina i darvoto na kategoriite vlizashe v greshnia klon,
# zatova nito edna kategoriya ne se iztrivashe. Vtoro: prazen `items` na
# stranica e lazha i celiyat obekt se vrashtashe kato EDIN red (ottam
# DELETE /api/products/ s prazen id i otgovor 405). Zatova pitame za
# SASHTESTVUVANETO na svoystvoto i samo varhu obekt, a ne varhu masiv.
function Spisak([string]$pat) {
    $otg = Zayavka ($api + $pat) 'GET' $null $token

    if ($otg.Kod -ne 200) { return @() }

    $razbrano = $otg.Telo | ConvertFrom-Json

    if ($razbrano -isnot [object[]] -and $null -ne $razbrano -and
        $null -ne $razbrano.PSObject.Properties['items']) {

        $redove = [object[]]@()
        if ($null -ne $razbrano.items) { $redove = [object[]]$razbrano.items }

        return $redove
    }

    return Masiv $otg.Telo
}

# Darvoto se razgava s opashka, a ne s vlozhena rekursivna funkciya: edno
# myasto, koeto i pochistvaneto, i proverka 59 polzvat.
function RazganatoDarvo($koreni) {
    $vsichki = New-Object System.Collections.Generic.List[object]
    $opashka = New-Object System.Collections.Generic.Queue[object]

    foreach ($koren in @($koreni)) {
        if ($null -ne $koren) { $opashka.Enqueue($koren) }
    }

    while ($opashka.Count -gt 0) {
        $vazel = $opashka.Dequeue()
        $vsichki.Add($vazel) | Out-Null

        foreach ($dete in @($vazel.children)) {
            if ($null -ne $dete) { $opashka.Enqueue($dete) }
        }
    }

    return $vsichki.ToArray()
}

function Pochisti {
    foreach ($produkt in (Spisak ('/api/products?search=' + $PREFIKS + '&pageSize=100'))) {
        # Trie se samo ot koshcheto (R178), zatova parvo se mesti tam.
        Zayavka ($api + '/api/products/trash') 'POST' (Json @{ ids = @($produkt.id) }) $token | Out-Null
        Zayavka ($api + '/api/products/' + $produkt.id) 'DELETE' $null $token | Out-Null
    }

    foreach ($prenasochvane in (Spisak ('/api/redirects?search=' + $PREFIKS + '&pageSize=200'))) {
        Zayavka ($api + '/api/redirects/' + $prenasochvane.id) 'DELETE' $null $token | Out-Null
    }

    # Dyrvoto se chisti otdolu nagore: roditel s deca otkazva s 409.
    $vsichki = @(RazganatoDarvo (Spisak '/api/categories'))

    foreach ($kategoriya in ($vsichki | Sort-Object -Property depth -Descending)) {
        if ($kategoriya.slug -like ($PREFIKS + '*')) {
            Zayavka ($api + '/api/categories/' + $kategoriya.id) 'DELETE' $null $token | Out-Null
        }
    }

    foreach ($marka in (Spisak ('/api/brands?search=' + $PREFIKS + '&pageSize=100'))) {
        Zayavka ($api + '/api/brands/' + $marka.id) 'DELETE' $null $token | Out-Null
    }
}

Pochisti

# --- Nastroykite, kakto sa predi pusk -----------------------------------
# Skriptat gi pipa i gi varshta nakraya. Chetat se predvaritelno, zashtoto
# vsyaka proverka sled tova pishe varhu tyah.

$predi = Zayavka ($api + '/api/seo/settings') 'GET' $null $token

if ($predi.Kod -ne 200) {
    Write-Host 'Nastroykite ne se prochetoha - bez tyah nyama kakvo da se varshta nakraya.' -ForegroundColor Red
    Write-Host ('       ' + $predi.Kod + ' ' + $predi.Telo) -ForegroundColor DarkGray
    exit 1
}

$iznachalni = $predi.Telo | ConvertFrom-Json

# Telo za zapis ot prochetenite nastroyki. Shablonite se prashtat vsichki
# navednazh, kakto gi prashta i ekranat.
function TeloNastroyki($nastroyki, [bool]$potvardi, [string]$robots, [string]$zaglavieNaProdukt, [string]$proizhod) {
    $shabloni = @()

    foreach ($shablon in $nastroyki.templates) {
        $zaglavie = [string]$shablon.title

        if ($shablon.kind -eq 'Product' -and $null -ne $zaglavieNaProdukt) {
            $zaglavie = $zaglavieNaProdukt
        }

        $shabloni += @{
            kind        = $shablon.kind
            title       = $zaglavie
            description = [string]$shablon.description
        }
    }

    $tekst = [string]$nastroyki.robotsTxt
    if ($null -ne $robots) { $tekst = $robots }

    $izhod = [string]$nastroyki.site.canonicalOrigin
    if ($null -ne $proizhod) { $izhod = $proizhod }

    return (Json @{
        templates              = $shabloni
        alternateName          = $nastroyki.site.alternateName
        canonicalOrigin        = $izhod
        legalName              = $nastroyki.organization.legalName
        vatId                  = $nastroyki.organization.vatId
        logoMediaAssetId       = $nastroyki.organization.logoMediaAssetId
        city                   = $nastroyki.organization.city
        postalCode             = $nastroyki.organization.postalCode
        country                = $nastroyki.organization.country
        sameAs                 = @($nastroyki.organization.sameAs)
        robotsTxt              = $tekst
        indexDrafts            = $nastroyki.indexDrafts
        indexFiltered          = $nastroyki.indexFiltered
        confirmRobotsBlocksAll = $potvardi
    })
}

function ZapishiNastroyki([string]$telo, [string]$kakvoToken) {
    return Zayavka ($api + '/api/seo/settings') 'PUT' $telo $kakvoToken
}

function VarniNastroykite {
    ZapishiNastroyki (TeloNastroyki $iznachalni $true $null $null $null) $token | Out-Null
}

# --- Scenata ------------------------------------------------------------

function Sazday([string]$pat, $telo) {
    return Zayavka ($api + $pat) 'POST' (Json $telo) $token
}

$roditelOtg = Sazday '/api/categories' @{ name = $IME_PISALKI; slug = $PREFIKS + '-pisalki' }
$roditel = ''
if ($roditelOtg.Kod -eq 201) { $roditel = ($roditelOtg.Telo | ConvertFrom-Json).id }

$deteOtg = Sazday '/api/categories' @{ parentId = $roditel; name = $IME_S_PERO; slug = $PREFIKS + '-s-pero' }
$dete = ''
if ($deteOtg.Kod -eq 201) { $dete = ($deteOtg.Telo | ConvertFrom-Json).id }

$skritaOtg = Sazday '/api/categories' @{ name = $IME_SKRITA; slug = $PREFIKS + '-skrita'; isActive = $false }
$skrita = ''
if ($skritaOtg.Kod -eq 201) { $skrita = ($skritaOtg.Telo | ConvertFrom-Json).slug }

$markaOtg = Sazday '/api/brands' @{ name = $IME_MARKA; slug = $PREFIKS + '-marka' }
$marka = ''
if ($markaOtg.Kod -eq 201) { $marka = ($markaOtg.Telo | ConvertFrom-Json).id }

$scenaOk = ($roditel -and $dete -and $skrita -and $marka)

Otchet '1. Scenata se vdiga (kategoriya, podkategoriya, skrita, marka)' $scenaOk `
    ('roditel: ' + $roditelOtg.Kod + ' dete: ' + $deteOtg.Kod + ' skrita: ' + $skritaOtg.Kod + ' marka: ' + $markaOtg.Kod)

if (-not $scenaOk) {
    Write-Host 'Bez scena ostalnite proverki nyama kakvo da merit.' -ForegroundColor Red
    VarniNastroykite
    exit 1
}

# Palen produkt: publikuvaneto iska snimka, dve opisaniya, GPSR poletata i
# aktiven variant s cena i artikulen nomer (R42).
$produktOtg = Sazday '/api/products' @{
    name                 = $IME_PRODUKT
    slug                 = $PREFIKS + '-produkt'
    kind                 = 'Instrument'
    categoryId           = $dete
    brandId              = $marka
    shortDescription     = $KRATKO
    description          = $PALNO
    manufacturerName    = 'Newell Brands'
    manufacturerAddress = 'Atlanta, GA, USA'
    euResponsibleName   = 'Newell Europe'
    euResponsibleAddress = 'Hoofddorp, Nederland'
    sku                  = $PREFIKS + '-0001'
    price                = 749.0
    stock                = 4
}

$produkt = ''
$produktSlug = ''
if ($produktOtg.Kod -eq 201) {
    $razbran = $produktOtg.Telo | ConvertFrom-Json
    $produkt = $razbran.id
    $produktSlug = $razbran.slug
}

$snimka = KachiSnimka $token
$snimkaId = ''
if ($snimka.Kod -eq 201 -or $snimka.Kod -eq 200) {
    $snimkaId = ($snimka.Telo | ConvertFrom-Json).media.id
}

if ($snimkaId) {
    Zayavka ($api + '/api/products/' + $produkt + '/images') 'PUT' (Json @{
        images = @(@{ mediaAssetId = $snimkaId; role = 'Main'; variantIds = @() })
    }) $token | Out-Null
}

$publikuvano = Zayavka ($api + '/api/products/' + $produkt + '/publish') 'POST' $null $token

Otchet '2. Produktat se publikuva (snimka, opisaniya, GPSR, variant)' `
    ($publikuvano.Kod -eq 200) `
    ('kod: ' + $publikuvano.Kod + ' ' + (Kod $publikuvano.Telo))

# Chernova: ostava nepalna narochno.
$chernovaOtg = Sazday '/api/products' @{
    name       = $IME_CHERNOVA
    slug       = $PREFIKS + '-chernova'
    kind       = 'Instrument'
    categoryId = $dete
    brandId    = $marka
}

$chernovaSlug = ''
if ($chernovaOtg.Kod -eq 201) { $chernovaSlug = ($chernovaOtg.Telo | ConvertFrom-Json).slug }

# --- Kartata na sayta ---------------------------------------------------

$indeks = Zayavka ($api + '/sitemap.xml')

Otchet '3. /sitemap.xml varshta indeks' `
    ($indeks.Kod -eq 200 -and $indeks.Telo -match '<sitemapindex') `
    ('kod: ' + $indeks.Kod)

$chasti = @('sitemap-stranici.xml', 'sitemap-kategorii.xml', 'sitemap-produkti.xml')
$lipsvashtiChasti = @($chasti | Where-Object { $indeks.Telo -notmatch [regex]::Escape($_) })

Otchet '4. Indeksat sochi kam chastite po vid' ($lipsvashtiChasti.Count -eq 0) `
    ('lipsvat: ' + ($lipsvashtiChasti -join ', '))

$produktiXml = Zayavka ($api + '/sitemap-produkti.xml')

Otchet '5. Chastta za produkti e urlset' `
    ($produktiXml.Kod -eq 200 -and $produktiXml.Telo -match '<urlset') `
    ('kod: ' + $produktiXml.Kod)

Otchet '6. Publikuvaniyat produkt e v kartata' `
    ($produktiXml.Telo -match [regex]::Escape('/produkt/' + $produktSlug)) `
    ('tarseno: /produkt/' + $produktSlug)

Otchet '7. Chernovata NE e v kartata' `
    ($produktiXml.Telo -notmatch [regex]::Escape('/produkt/' + $chernovaSlug)) `
    ('tarseno: /produkt/' + $chernovaSlug)

$kategoriiXml = Zayavka ($api + '/sitemap-kategorii.xml')

Otchet '8. Aktivnata kategoriya e v kartata' `
    ($kategoriiXml.Telo -match [regex]::Escape('/kategoriya/' + $PREFIKS + '-s-pero')) ''

Otchet '9. Neaktivnata kategoriya NE e v kartata' `
    ($kategoriiXml.Telo -notmatch [regex]::Escape('/kategoriya/' + $skrita)) `
    ('tarseno: /kategoriya/' + $skrita)

Otchet '10. lastmod idva ot UpdatedAt' ($kategoriiXml.Telo -match '<lastmod>20') ''

$nepoznataChast = Zayavka ($api + '/sitemap-statii.xml')

Otchet '11. Nepoznata chast e 404, ne prazna karta' ($nepoznataChast.Kod -eq 404) `
    ('kod: ' + $nepoznataChast.Kod)

# --- robots.txt ---------------------------------------------------------

$robotsOtg = Zayavka ($api + '/robots.txt')

Otchet '12. /robots.txt varshta bezopasnoto podrazbirane' `
    ($robotsOtg.Kod -eq 200 -and $robotsOtg.Telo -match 'Disallow: /api/') `
    ('kod: ' + $robotsOtg.Kod)

Otchet '13. /robots.txt sochi kam kartata na sayta' `
    ($robotsOtg.Telo -match 'Sitemap: https?://[^\s]+/sitemap\.xml') ''

$svoyRobots = "User-agent: *`nDisallow: /" + $PREFIKS + '/'
$sSvoyRobots = ZapishiNastroyki (TeloNastroyki $iznachalni $false $svoyRobots $null $null) $token

$robotsSled = Zayavka ($api + '/robots.txt')

Otchet '14. /robots.txt varshta teksta ot nastroykite' `
    ($sSvoyRobots.Kod -eq 200 -and $robotsSled.Telo -match [regex]::Escape('Disallow: /' + $PREFIKS + '/')) `
    ('zapis: ' + $sSvoyRobots.Kod)

$blokira = "User-agent: *`nDisallow: /"
$bezPotvarzhdenie = ZapishiNastroyki (TeloNastroyki $iznachalni $false $blokira $null $null) $token

Otchet '15. Disallow: / bez potvarzhdenie se otkazva' `
    ($bezPotvarzhdenie.Kod -eq 400 -and (Kod $bezPotvarzhdenie.Telo) -eq 'seo.robots_blocks_everything') `
    ('kod: ' + $bezPotvarzhdenie.Kod + ' ' + (Kod $bezPotvarzhdenie.Telo))

$sPotvarzhdenie = ZapishiNastroyki (TeloNastroyki $iznachalni $true $blokira $null $null) $token
$robotsBlokiran = Zayavka ($api + '/robots.txt')

Otchet '16. S potvarzhdenie minava i faylat go nosi' `
    ($sPotvarzhdenie.Kod -eq 200 -and $robotsBlokiran.Telo -match 'Disallow: /') `
    ('kod: ' + $sPotvarzhdenie.Kod)

$prazen = ZapishiNastroyki (TeloNastroyki $iznachalni $true '' $null $null) $token
$robotsPrazen = Zayavka ($api + '/robots.txt')

Otchet '17. Prazna stoynost varshta podrazbiraneto' `
    ($prazen.Kod -eq 200 -and $robotsPrazen.Telo -match 'Disallow: /hangfire') `
    ('kod: ' + $prazen.Kod)

# --- Shablonite ---------------------------------------------------------

$nastroykiOtg = Zayavka ($api + '/api/seo/settings') 'GET' $null $token
$nastroyki = $null
if ($nastroykiOtg.Kod -eq 200) { $nastroyki = $nastroykiOtg.Telo | ConvertFrom-Json }

Otchet '18. Nastroykite davat sedem vida stranica s promenlivite im' `
    ($null -ne $nastroyki -and @($nastroyki.templates).Count -eq 7) `
    ('vidove: ' + @($nastroyki.templates).Count)

$nepoznata = ZapishiNastroyki (TeloNastroyki $iznachalni $true $null '{{name}} - {{brnd}}' $null) $token

Otchet '19. Shablon s nepoznata promenliva se otkazva' `
    ($nepoznata.Kod -eq 400 -and $nepoznata.Telo -match 'brnd') `
    ('kod: ' + $nepoznata.Kod + ' ' + (Kod $nepoznata.Telo))

$svoyShablon = ZapishiNastroyki (TeloNastroyki $iznachalni $true $null ('{{name}} ot {{brand}} - ' + $PREFIKS) $null) $token

$stranicaNaProdukta = Zayavka ($api + '/produkt/' + $produktSlug)
$zaglavieOtShablon = Zaglavie $stranicaNaProdukta.Telo

Otchet '20. Produkt bez meta zaglavie go vzima ot shablona' `
    ($svoyShablon.Kod -eq 200 -and $zaglavieOtShablon -match [regex]::Escape($PREFIKS) `
        -and $zaglavieOtShablon -match [regex]::Escape($IME_PRODUKT)) `
    ('zaglavie: ' + $zaglavieOtShablon)

$sSvoeZaglavie = Zayavka ($api + '/api/products/' + $produkt) 'PUT' (Json @{
    name                 = $IME_PRODUKT
    slug                 = $produktSlug
    kind                 = 'Instrument'
    categoryId           = $dete
    brandId              = $marka
    shortDescription     = $KRATKO
    description          = $PALNO
    metaTitle            = $SVOE_ZAGLAVIE
    manufacturerName    = 'Newell Brands'
    manufacturerAddress = 'Atlanta, GA, USA'
    euResponsibleName   = 'Newell Europe'
    euResponsibleAddress = 'Hoofddorp, Nederland'
}) $token

$stranicaSSvoe = Zayavka ($api + '/produkt/' + $produktSlug)

Otchet '21. Svoeto meta zaglavie bie shablona' `
    ($sSvoeZaglavie.Kod -eq 200 -and (Zaglavie $stranicaSSvoe.Telo) -eq $SVOE_ZAGLAVIE) `
    ('zaglavie: ' + (Zaglavie $stranicaSSvoe.Telo))

# --- meta robots i kanonichen adres -------------------------------------

Otchet '22. Publikuvaniyat produkt se indeksira' `
    ((Robots $stranicaSSvoe.Telo) -eq 'index, follow') `
    ('robots: ' + (Robots $stranicaSSvoe.Telo))

$stranicaNaChernova = Zayavka ($api + '/produkt/' + $chernovaSlug)

Otchet '23. Chernovata nosi noindex, nofollow (ne 404)' `
    ($stranicaNaChernova.Kod -eq 200 -and (Robots $stranicaNaChernova.Telo) -eq 'noindex, nofollow') `
    ('kod: ' + $stranicaNaChernova.Kod + ' robots: ' + (Robots $stranicaNaChernova.Telo))

$patNaKategoriyata = '/kategoriya/' + $PREFIKS + '-s-pero'
$filtrirana = Zayavka ($api + $patNaKategoriyata + '?cvyat=cheren&cena=do-100')

Otchet '24. Filtriranata kategoriya nosi noindex, follow' `
    ((Robots $filtrirana.Telo) -eq 'noindex, follow') `
    ('robots: ' + (Robots $filtrirana.Telo))

Otchet '25. Kanonichniyat adres na filtriranata e bez parametri' `
    ((Kanonichen $filtrirana.Telo) -match ([regex]::Escape($patNaKategoriyata) + '$')) `
    ('kanonichen: ' + (Kanonichen $filtrirana.Telo))

$stranicaDve = Zayavka ($api + $patNaKategoriyata + '?page=2')

Otchet '26. Stranica 2 ima SVOY kanonichen adres' `
    ((Kanonichen $stranicaDve.Telo) -match ([regex]::Escape($patNaKategoriyata + '?page=2') + '$')) `
    ('kanonichen: ' + (Kanonichen $stranicaDve.Telo))

Otchet '27. Stranica 2 se indeksira' ((Robots $stranicaDve.Telo) -eq 'index, follow') `
    ('robots: ' + (Robots $stranicaDve.Telo))

$stranicaEdno = Zayavka ($api + $patNaKategoriyata + '?page=1')

Otchet '28. Stranica 1 e bez parametar v kanonichniya adres' `
    ((Kanonichen $stranicaEdno.Telo) -match ([regex]::Escape($patNaKategoriyata) + '$')) `
    ('kanonichen: ' + (Kanonichen $stranicaEdno.Telo))

# --- Razmetka i trohi ---------------------------------------------------

Otchet '29. Produktat v podkategoriya nosi BreadcrumbList s tri trohi' `
    ($stranicaSSvoe.Telo -match 'BreadcrumbList' -and $stranicaSSvoe.Telo -match '"position":3') ''

Otchet '30. Trohite se risuvat i v tyaloto' `
    ($stranicaSSvoe.Telo -match 'aria-label' -and $stranicaSSvoe.Telo -match [regex]::Escape($patNaKategoriyata)) ''

$nachalna = Zayavka ($api + '/')

Otchet '31. Nachalnata e bez trohi' ($nachalna.Telo -notmatch 'BreadcrumbList') ''

Otchet '32. Razmetkata e Organization i OnlineStore' `
    ($nachalna.Telo -match '"Organization"' -and $nachalna.Telo -match '"OnlineStore"') ''

Otchet '33. Razmetkata e i WebSite, varzan kam organizaciyata' `
    ($nachalna.Telo -match '"WebSite"' -and $nachalna.Telo -match '#organization') ''

Otchet '34. SearchAction go NYAMA (premahnat ot Google na 29.11.2024)' `
    ($nachalna.Telo -notmatch 'SearchAction') ''

$nyama = Zayavka ($api + '/produkt/nyama-takav-' + $PREFIKS)

Otchet '35. Nepoznat adres e 404' ($nyama.Kod -eq 404) ('kod: ' + $nyama.Kod)

# --- Pregledat ----------------------------------------------------------

$pregled = Zayavka ($api + '/api/seo/preview?kind=Product&id=' + $produkt) 'GET' $null $token
$pregledanoZaglavie = ''
if ($pregled.Kod -eq 200) { $pregledanoZaglavie = ($pregled.Telo | ConvertFrom-Json).title }

Otchet '36. Pregledat pokazva sashtoto zaglavie kakto stranicata' `
    ($pregled.Kod -eq 200 -and $pregledanoZaglavie -eq (Zaglavie $stranicaSSvoe.Telo)) `
    ('pregled: ' + $pregledanoZaglavie)

$nepoznatVid = Zayavka ($api + '/api/seo/preview?kind=Nyama') 'GET' $null $token

Otchet '37. Nepoznat vid stranica v pregleda se otkazva' `
    ($nepoznatVid.Kod -eq 400 -and (Kod $nepoznatVid.Telo) -eq 'seo.unknown_page_kind') `
    ('kod: ' + $nepoznatVid.Kod + ' ' + (Kod $nepoznatVid.Telo))

# --- Pravata ------------------------------------------------------------

$redaktorPishe = ZapishiNastroyki (TeloNastroyki $iznachalni $true $null $null $null) $tokenRedaktor
$upravitelPishe = ZapishiNastroyki (TeloNastroyki $iznachalni $true $null $null $null) $tokenUpravitel

Otchet '38. Redaktorat ne promenya SEO nastroykite' ($redaktorPishe.Kod -eq 403) `
    ('kod: ' + $redaktorPishe.Kod)

Otchet '39. Upravitelyat ne promenya SEO nastroykite' ($upravitelPishe.Kod -eq 403) `
    ('kod: ' + $upravitelPishe.Kod)

$redaktorPregled = Zayavka ($api + '/api/seo/preview?kind=Home') 'GET' $null $tokenRedaktor

Otchet '40. Redaktorat vizhda pregleda' ($redaktorPregled.Kod -eq 200) `
    ('kod: ' + $redaktorPregled.Kod)

# --- Prenasochvaniyata --------------------------------------------------

function SazdayPrenasochvane([string]$ot, [string]$kam, [int]$kod, [string]$kakvoToken) {
    $telo = Json @{ fromPath = $ot; toPath = $kam; statusCode = $kod }

    return Zayavka ($api + '/api/redirects') 'POST' $telo $kakvoToken
}

$rachno = SazdayPrenasochvane ('/' + $PREFIKS + '-staro') $patNaKategoriyata 301 $token
$rachnoId = ''
if ($rachno.Kod -eq 201) { $rachnoId = ($rachno.Telo | ConvertFrom-Json).id }

Otchet '41. Rachnoto prenasochvane se sazdava' ($rachno.Kod -eq 201) `
    ('kod: ' + $rachno.Kod + ' ' + (Kod $rachno.Telo))

$sledvane = Prenasochvane ($api + '/' + $PREFIKS + '-staro')

Otchet '42. Stariyat adres varshta 301 kam noviya' `
    ($sledvane.Kod -eq 301 -and $sledvane.Adres -eq $patNaKategoriyata) `
    ('kod: ' + $sledvane.Kod + ' kam: ' + $sledvane.Adres)

$sParametri = Prenasochvane ($api + '/' + $PREFIKS + '-staro?utm_source=proba')

Otchet '43. Parametrite ostavat pri prenasochvane' `
    ($sParametri.Adres -eq ($patNaKategoriyata + '?utm_source=proba')) `
    ('kam: ' + $sParametri.Adres)

$kamSebeSi = SazdayPrenasochvane ('/' + $PREFIKS + '-edno') ('/' + $PREFIKS + '-edno') 301 $token

Otchet '44. Adres kam sebe si se otkazva' `
    ($kamSebeSi.Kod -eq 400 -and (Kod $kamSebeSi.Telo) -eq 'redirect.from_equals_to') `
    ('kod: ' + $kamSebeSi.Kod + ' ' + (Kod $kamSebeSi.Telo))

$zaet = SazdayPrenasochvane ('/' + $PREFIKS + '-staro') ('/' + $PREFIKS + '-drugo') 301 $token

Otchet '45. Zaet adres se otkazva vmesto da se prezapishe' `
    ($zaet.Kod -eq 409 -and (Kod $zaet.Telo) -eq 'redirect.from_taken') `
    ('kod: ' + $zaet.Kod + ' ' + (Kod $zaet.Telo))

$cikal = SazdayPrenasochvane $patNaKategoriyata ('/' + $PREFIKS + '-staro') 301 $token

Otchet '46. Cikal se otkazva' `
    ($cikal.Kod -eq 409 -and (Kod $cikal.Telo) -eq 'redirect.cycle') `
    ('kod: ' + $cikal.Kod + ' ' + (Kod $cikal.Telo))

$veriga = SazdayPrenasochvane ('/' + $PREFIKS + '-treto') ('/' + $PREFIKS + '-staro') 301 $token
$verigaKam = ''
if ($veriga.Kod -eq 201) { $verigaKam = ($veriga.Telo | ConvertFrom-Json).toPath }

Otchet '47. Verigata se sviva do kraynia adres' `
    ($veriga.Kod -eq 201 -and $verigaKam -eq $patNaKategoriyata) `
    ('kam: ' + $verigaKam)

$chuzhdDomein = SazdayPrenasochvane ('https://chuzhd.example/' + $PREFIKS) $patNaKategoriyata 301 $token

Otchet '48. Palen adres s domein se otkazva' ($chuzhdDomein.Kod -eq 400) `
    ('kod: ' + $chuzhdDomein.Kod)

$vremenno = SazdayPrenasochvane ('/' + $PREFIKS + '-vremenno') $patNaKategoriyata 302 $token
$vremennoKod = 0
if ($vremenno.Kod -eq 201) { $vremennoKod = ($vremenno.Telo | ConvertFrom-Json).statusCode }

Otchet '49. Kod 302 se pazi za vremennite sluchai' ($vremennoKod -eq 302) `
    ('kod v reda: ' + $vremennoKod)

$spisakOt = Zayavka ($api + '/api/redirects?search=' + $PREFIKS + '-staro') 'GET' $null $token
$spisakKam = Zayavka ($api + '/api/redirects?search=' + $PREFIKS + '-s-pero&pageSize=200') 'GET' $null $token

$namerenOt = $spisakOt.Telo -match [regex]::Escape('/' + $PREFIKS + '-staro')
$namerenKam = $spisakKam.Telo -match [regex]::Escape($patNaKategoriyata)

Otchet '50. Spisakat tarsi v dvata adresa' ($namerenOt -and $namerenKam) `
    ('ot: ' + $namerenOt + ' kam: ' + $namerenKam)

# Avtomatichen red: smyana na slug na marka (Etap 3).
$noviyatSlug = $PREFIKS + '-marka-nova'

Zayavka ($api + '/api/brands/' + $marka) 'PUT' (Json @{
    name     = $IME_MARKA
    slug     = $noviyatSlug
    isActive = $true
}) $token | Out-Null

$rachniteSamo = Zayavka ($api + '/api/redirects?manual=true&pageSize=200') 'GET' $null $token
$avtomatichniteSamo = Zayavka ($api + '/api/redirects?manual=false&pageSize=200') 'GET' $null $token

$rachnoVRachnite = $rachniteSamo.Telo -match [regex]::Escape('/' + $PREFIKS + '-staro')
$markaVAvtomatichnite = $avtomatichniteSamo.Telo -match [regex]::Escape('/marka/' + $PREFIKS + '-marka')
$markaNeVRachnite = $rachniteSamo.Telo -notmatch [regex]::Escape('/marka/' + $PREFIKS + '-marka')

Otchet '51. Filtarat razlichava rachnite ot avtomatichnite' `
    ($rachnoVRachnite -and $markaVAvtomatichnite -and $markaNeVRachnite) `
    ('rachno: ' + $rachnoVRachnite + ' avtomatichno: ' + $markaVAvtomatichnite)

$stariyatAdresNaMarkata = Prenasochvane ($api + '/marka/' + $PREFIKS + '-marka')

Otchet '52. Smyanata na slug darzhi stariya adres zhiv s 301' `
    ($stariyatAdresNaMarkata.Kod -eq 301 -and $stariyatAdresNaMarkata.Adres -eq ('/marka/' + $noviyatSlug)) `
    ('kod: ' + $stariyatAdresNaMarkata.Kod + ' kam: ' + $stariyatAdresNaMarkata.Adres)

$redaktorDobavya = SazdayPrenasochvane ('/' + $PREFIKS + '-redaktor') $patNaKategoriyata 301 $tokenRedaktor
$redaktorChete = Zayavka ($api + '/api/redirects?pageSize=1') 'GET' $null $tokenRedaktor

Otchet '53. Redaktorat vizhda spisaka, no ne dobavya' `
    ($redaktorChete.Kod -eq 200 -and $redaktorDobavya.Kod -eq 403) `
    ('chete: ' + $redaktorChete.Kod + ' dobavya: ' + $redaktorDobavya.Kod)

$iztrito = Zayavka ($api + '/api/redirects/' + $rachnoId) 'DELETE' $null $token
$vtoroIztrivane = Zayavka ($api + '/api/redirects/' + $rachnoId) 'DELETE' $null $token

Otchet '54. Iztrivaneto maha reda, vtoriyat opit e 404' `
    ($iztrito.Kod -eq 204 -and $vtoroIztrivane.Kod -eq 404) `
    ('parvo: ' + $iztrito.Kod + ' vtoro: ' + $vtoroIztrivane.Kod)

# --- Kanonichniyat proizhod ---------------------------------------------

$sProizhod = ZapishiNastroyki (TeloNastroyki $iznachalni $true $null $null 'https://pero.example') $token
$indeksSProizhod = Zayavka ($api + '/sitemap.xml')

Otchet '55. Kanonichniyat proizhod ot nastroykite bie adresa na zayavkata' `
    ($sProizhod.Kod -eq 200 -and $indeksSProizhod.Telo -match 'https://pero\.example/sitemap-') `
    ('zapis: ' + $sProizhod.Kod)

VarniNastroykite

$indeksSled = Zayavka ($api + '/sitemap.xml')

Otchet '56. Nastroykite se varshtat kakto sa bili' `
    ($indeksSled.Telo -notmatch 'pero\.example') ''

# --- Ekranite v panela --------------------------------------------------
# Proverkata e po fayl, ne po HTTP: urokat ot Etap 4 e, che ekran, do koyto
# ne stiga marshrut, minava vsichki proverki po HTTP i vse pak go nyama.

$marshruti = Join-Path $koren 'frontend\admin\src\App.tsx'
$marshrutiTekst = ''
if (Test-Path $marshruti) { $marshrutiTekst = [IO.File]::ReadAllText($marshruti, [Text.Encoding]::UTF8) }

$ochakvani = @("'nastroyki'", "'nastroyki/seo'", "'nastroyki/prenasochvaniya'")
$lipsvashtiMarshruti = @($ochakvani | Where-Object { $marshrutiTekst -notmatch [regex]::Escape($_) })

Otchet '57. Trite ekrana imat marshrut v panela' ($lipsvashtiMarshruti.Count -eq 0) `
    ('lipsvat: ' + ($lipsvashtiMarshruti -join ', '))

$vhod = Join-Path $koren 'frontend\admin\src\pages\NastroykiPage.tsx'
$vhodTekst = ''
if (Test-Path $vhod) { $vhodTekst = [IO.File]::ReadAllText($vhod, [Text.Encoding]::UTF8) }

$vrazki = @('/nastroyki/seo', '/nastroyki/prenasochvaniya')
$lipsvashtiVrazki = @($vrazki | Where-Object { $vhodTekst -notmatch [regex]::Escape($_) })

Otchet '58. Vhodat v nastroykite vodi do dvata ekrana' ($lipsvashtiVrazki.Count -eq 0) `
    ('lipsvat: ' + ($lipsvashtiVrazki -join ', '))

# --- Pochistvane --------------------------------------------------------

Pochisti

Zayavka ($api + '/api/brands/' + $marka) 'DELETE' $null $token | Out-Null

# Broyat sam ne kazva kakvo e ostanalo, a tochno tova tryabva na sledvashtia
# pusk. Zatova ostatatsite se izbroyavat po ime - i kategoriite i markite
# sashto, zashtoto imenno tyah propusna parviyat variant na tazi proverka.
$ostanali = New-Object System.Collections.Generic.List[string]

foreach ($red in @(Spisak ('/api/products?search=' + $PREFIKS + '&pageSize=100'))) {
    $ostanali.Add('produkt ' + $red.slug)
}

foreach ($red in @(Spisak ('/api/redirects?search=' + $PREFIKS + '&pageSize=200'))) {
    $ostanali.Add('prenasochvane ' + $red.fromPath)
}

foreach ($red in @(Spisak ('/api/brands?search=' + $PREFIKS + '&pageSize=100'))) {
    $ostanali.Add('marka ' + $red.slug)
}

foreach ($vazel in @(RazganatoDarvo (Spisak '/api/categories'))) {
    if ($vazel.slug -like ($PREFIKS + '*')) { $ostanali.Add('kategoriya ' + $vazel.slug) }
}

Otchet '59. Skriptat se chisti sled sebe si' ($ostanali.Count -eq 0) `
    ('ostatatsi: ' + $(if ($ostanali.Count -eq 0) { '0' } else { $ostanali -join ', ' }))

# --- Dokumentaciyata ----------------------------------------------------

$dokumenti = @(
    [pscustomobject]@{ Pat = 'docs\api.md'; Dumi = @('sitemap', 'redirects') },
    [pscustomobject]@{ Pat = 'docs\dnevnik.md'; Dumi = @('6.7', 'UrlRedirectMiddleware') },
    [pscustomobject]@{ Pat = 'docs\plan.md'; Dumi = @('etap-06-seo') }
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

Otchet '60. Dokumentaciyata e dopalnena za Etap 6' ($lipsvashti.Count -eq 0) `
    ($lipsvashti -join '; ')

# --- Kray ---------------------------------------------------------------

Get-Process -Name Pero.Api -ErrorAction SilentlyContinue | Stop-Process -Force

Write-Host ''
$cvyatNaReda = 'Green'
if ($script:uspeh -ne $script:obshto) { $cvyatNaReda = 'Red' }
Write-Host ('Rezultat: ' + $script:uspeh + ' ot ' + $script:obshto) -ForegroundColor $cvyatNaReda
Write-Host 'API-to e spryano zaradi bilda. Pusni .\tools\start.ps1, ako shte probvash v brauzara.' -ForegroundColor DarkGray
Write-Host ''

if ($script:uspeh -ne $script:obshto) { exit 1 }
