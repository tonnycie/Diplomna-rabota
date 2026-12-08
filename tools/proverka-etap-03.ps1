# Proveryava kriteriite za gotovnost na Etap 3 (taksonomiya, F2.1).
# Pushta se ot korena na hranilishteto:  .\tools\proverka-etap-03.ps1
# Predi tova tryabva da varvi API-to:    .\tools\start.ps1
#
# Saobshteniyata sa na latinica narochno: Windows PowerShell 5.1 chete .ps1
# sas sistemnata kodova stranica i kirilica v niz bez BOM chupi razbora.
# Imenata na kirilica, nuzhni za transliteraciyata, se sglobyavat ot kodove.
#
# Skriptat se CHISTI sled sebe si i pochistva ostatacite ot predishen pusk:
# vsichko, koeto sazdava, nosi prefiks `p03-`. Taka vtoriyat pusk ne pada s
# "zaet adres" - pouka ot Etap 2, kadeto skript, pisan bez da e pushtan, ne
# minavashe vtori pat.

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
        # sistemnata kodova stranica i kirilicata stiga do servara
        # razvalena - a tochno neya proveryavame.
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

function Duma([int[]]$kodove) {
    return -join ($kodove | ForEach-Object { [char]$_ })
}

# --- Vhod ---------------------------------------------------------------

Write-Host ''
Write-Host 'Etap 3 - taksonomiya' -ForegroundColor Cyan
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
    $telo = @{ email = $imeyl; password = $parola } | ConvertTo-Json -Compress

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

# --- Pochistvane ---------------------------------------------------------

$PREFIKS = 'p03-'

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

function PochistiKategorii([string[]]$slugove) {
    $vsichki = Splesni (Darvoto) 0

    $zaTriene = $vsichki | Where-Object {
        $tozi = $_
        $_.Slug.StartsWith($PREFIKS) -or ($slugove | Where-Object { $_ -eq $tozi.Slug })
    }

    # Ot nay-dalbokite nagore: kategoriya s deca ne se trie (R24).
    foreach ($red in ($zaTriene | Sort-Object -Property Nivo -Descending)) {
        Zayavka ($api + '/api/categories/' + $red.Id) 'DELETE' $null $token | Out-Null
    }
}

function PochistiMarki {
    $otg = Zayavka ($api + '/api/brands?search=' + $PREFIKS + '&pageSize=100') 'GET' $null $token

    if ($otg.Kod -ne 200) { return }

    foreach ($marka in ($otg.Telo | ConvertFrom-Json).items) {
        $serii = Zayavka ($api + '/api/brands/' + $marka.id + '/series') 'GET' $null $token

        if ($serii.Kod -eq 200) {
            foreach ($seriya in ($serii.Telo | ConvertFrom-Json)) {
                Zayavka ($api + '/api/series/' + $seriya.id) 'DELETE' $null $token | Out-Null
            }
        }

        Zayavka ($api + '/api/brands/' + $marka.id) 'DELETE' $null $token | Out-Null
    }
}

function PochistiTagove {
    $otg = Zayavka ($api + '/api/tags?search=' + $PREFIKS + '&pageSize=100') 'GET' $null $token

    if ($otg.Kod -ne 200) { return }

    foreach ($tag in ($otg.Telo | ConvertFrom-Json).items) {
        Zayavka ($api + '/api/tags/' + $tag.id) 'DELETE' $null $token | Out-Null
    }
}

$IME_PISALKI = Duma @(0x041F, 0x0438, 0x0441, 0x0430, 0x043B, 0x043A, 0x0438, 0x0020, 0x0441, 0x0020, 0x043F, 0x0435, 0x0440, 0x043E)
$IME_SHTARKEL = Duma @(0x042A, 0x0433, 0x044A, 0x043B, 0x044A, 0x0442, 0x0020, 0x043D, 0x0430, 0x0020, 0x0449, 0x044A, 0x0440, 0x043A, 0x0435, 0x043B, 0x0430)

$SLUG_PISALKI = 'pisalki-s-pero'
$SLUG_SHTARKEL = 'agalat-na-shtarkela'

PochistiKategorii @($SLUG_PISALKI, $SLUG_SHTARKEL)
PochistiMarki
PochistiTagove

# --- Kategorii -----------------------------------------------------------

function SazdayKategoriya([string]$ime, [string]$slug, $roditel) {
    $telo = @{ parentId = $roditel; name = $ime; slug = $slug } | ConvertTo-Json -Compress

    return Zayavka ($api + '/api/categories') 'POST' $telo $token
}

$koreniyat = SazdayKategoriya ($PREFIKS + 'koren') ($PREFIKS + 'koren') $null
$idKoren = ''
if ($koreniyat.Kod -eq 201) { $idKoren = ($koreniyat.Telo | ConvertFrom-Json).id }

$srednata = SazdayKategoriya ($PREFIKS + 'sredna') ($PREFIKS + 'sredna') $idKoren
$idSredna = ''
if ($srednata.Kod -eq 201) { $idSredna = ($srednata.Telo | ConvertFrom-Json).id }

$listoto = SazdayKategoriya ($PREFIKS + 'listo') ($PREFIKS + 'listo') $idSredna
$idListo = ''
$nivoListo = -1
if ($listoto.Kod -eq 201) {
    $razbrano = $listoto.Telo | ConvertFrom-Json
    $idListo = $razbrano.id
    $nivoListo = [int]$razbrano.depth
}

Otchet '1. Darvo ot tri nivo se sazdava' `
    ($koreniyat.Kod -eq 201 -and $srednata.Kod -eq 201 -and $listoto.Kod -eq 201 -and $nivoListo -eq 2) `
    ('kodove: ' + $koreniyat.Kod + '/' + $srednata.Kod + '/' + $listoto.Kod + ', nivo: ' + $nivoListo)

$podroben = Zayavka ($api + '/api/categories/' + $idListo) 'GET' $null $token
$broyTrohi = 0
if ($podroben.Kod -eq 200) { $broyTrohi = ($podroben.Telo | ConvertFrom-Json).breadcrumbs.Count }

Otchet '2. Trohite na listoto sa tri' ($broyTrohi -eq 3) ('broi: ' + $broyTrohi)

$telo = @{ parentId = $idListo } | ConvertTo-Json -Compress
$cikal = Zayavka ($api + '/api/categories/' + $idKoren + '/move') 'POST' $telo $token

Otchet '3. Premestvane pod svoeto dete se otkazva' `
    ($cikal.Kod -eq 409 -and (Kod $cikal.Telo) -eq 'category.cycle') `
    ('kod: ' + $cikal.Kod + ' ' + (Kod $cikal.Telo))

$drugiyat = SazdayKategoriya ($PREFIKS + 'drug-koren') ($PREFIKS + 'drug-koren') $null
$idDrug = ''
if ($drugiyat.Kod -eq 201) { $idDrug = ($drugiyat.Telo | ConvertFrom-Json).id }

$telo = @{ parentId = $idDrug } | ConvertTo-Json -Compress
$premestvane = Zayavka ($api + '/api/categories/' + $idSredna + '/move') 'POST' $telo $token

$podroben = Zayavka ($api + '/api/categories/' + $idListo) 'GET' $null $token
$novoNivo = -1
if ($podroben.Kod -eq 200) { $novoNivo = [int]($podroben.Telo | ConvertFrom-Json).depth }

Otchet '4. Premestvaneto obnovyava celiya poddarvo' `
    ($premestvane.Kod -eq 200 -and $novoNivo -eq 2) `
    ('kod: ' + $premestvane.Kod + ', nivo na listoto: ' + $novoNivo)

$triene = Zayavka ($api + '/api/categories/' + $idDrug) 'DELETE' $null $token

Otchet '5. Kategoriya s deca ne se trie' `
    ($triene.Kod -eq 409 -and (Kod $triene.Telo) -eq 'category.has_children') `
    ('kod: ' + $triene.Kod + ' ' + (Kod $triene.Telo))

$zaet = SazdayKategoriya ($PREFIKS + 'zaet') ($PREFIKS + 'koren') $null

Otchet '6. Zaet adres se otkazva' `
    ($zaet.Kod -eq 409 -and (Kod $zaet.Telo) -eq 'taxonomy.slug_taken') `
    ('kod: ' + $zaet.Kod + ' ' + (Kod $zaet.Telo))

$pisalki = SazdayKategoriya $IME_PISALKI $null $null
$slugPisalki = ''
if ($pisalki.Kod -eq 201) { $slugPisalki = ($pisalki.Telo | ConvertFrom-Json).slug }

Otchet '7. Imeto dava adres po Zakona za transliteraciyata' `
    ($slugPisalki -eq $SLUG_PISALKI) ('poluchen: ' + $slugPisalki)

$shtarkel = SazdayKategoriya $IME_SHTARKEL $null $null
$slugShtarkel = ''
if ($shtarkel.Kod -eq 201) { $slugShtarkel = ($shtarkel.Telo | ConvertFrom-Json).slug }

Otchet '8. Golyamata bukva i shtu-to izlizat pravilno' `
    ($slugShtarkel -eq $SLUG_SHTARKEL) ('poluchen: ' + $slugShtarkel)

# Tavanat e shest nivata (CategoryTree.MaxDepth), znachi nay-dalbokoto
# pozvoleno nivo e dalbochina 5 - koren plus pet.
#
# Proveryava se DALBOCHINATA, ne kolko pati e minal cikalat: broyat na
# uspeshnite sazdavaniya zavisi ot tova kolko dalboko e veche `p03-drug-koren`,
# a zakovan broi bi bil tvardenie za dannite, ne za povedenieto. Parviyat vid
# na tazi proverka chakashe chetiri i padashe, dokato kodat e veren.
$predishen = $idDrug
$nayDalboko = -1
$posledenKod = 0

for ($nivo = 1; $nivo -le 7; $nivo++) {
    $ime = $PREFIKS + 'nivo-' + $nivo
    $otg = SazdayKategoriya $ime $ime $predishen
    $posledenKod = $otg.Kod

    if ($otg.Kod -ne 201) { break }

    $razbrano = $otg.Telo | ConvertFrom-Json
    $predishen = $razbrano.id
    $nayDalboko = [int]$razbrano.depth
}

Otchet '9. Darvoto spira na shesto nivo' `
    ($posledenKod -eq 400 -and $nayDalboko -eq 5) `
    ('posleden kod: ' + $posledenKod + ', nay-dalboko sazdadeno: ' + $nayDalboko)

if ($tokenRedaktor) {
    $chetene = Zayavka ($api + '/api/categories') 'GET' $null $tokenRedaktor

    $telo = @{ name = $PREFIKS + 'redaktorska' } | ConvertTo-Json -Compress
    $pisane = Zayavka ($api + '/api/categories') 'POST' $telo $tokenRedaktor

    Otchet '10. Redaktorat chete darvoto, no ne pishe' `
        ($chetene.Kod -eq 200 -and $pisane.Kod -eq 403) `
        ('chetene: ' + $chetene.Kod + ', pisane: ' + $pisane.Kod)
}
else {
    Otchet '10. Redaktorat chete darvoto, no ne pishe' $false 'vhodat s redaktor ne stana'
}

# --- Marki i serii -------------------------------------------------------

function SazdayMarka([string]$ime) {
    $telo = @{ name = $ime; slug = $ime } | ConvertTo-Json -Compress

    return Zayavka ($api + '/api/brands') 'POST' $telo $token
}

$parva = SazdayMarka ($PREFIKS + 'marka-alfa')
$vtora = SazdayMarka ($PREFIKS + 'marka-beta')

$idParva = ''
$idVtora = ''
if ($parva.Kod -eq 201) { $idParva = ($parva.Telo | ConvertFrom-Json).id }
if ($vtora.Kod -eq 201) { $idVtora = ($vtora.Telo | ConvertFrom-Json).id }

$telo = @{ name = 'Classic'; slug = 'classic' } | ConvertTo-Json -Compress
$seriyaParva = Zayavka ($api + '/api/brands/' + $idParva + '/series') 'POST' $telo $token
$seriyaVtora = Zayavka ($api + '/api/brands/' + $idVtora + '/series') 'POST' $telo $token

Otchet '11. Seriya s edno ime pod dve marki e pozvolena' `
    ($seriyaParva.Kod -eq 201 -and $seriyaVtora.Kod -eq 201) `
    ('kodove: ' + $seriyaParva.Kod + '/' + $seriyaVtora.Kod)

$telo = @{ name = 'Classic'; slug = 'classic' } | ConvertTo-Json -Compress
$dve = Zayavka ($api + '/api/brands/' + $idParva + '/series') 'POST' $telo $token

Otchet '12. Vtora seriya sas sashtiya adres pod edna marka se otkazva' `
    ($dve.Kod -eq 409 -and (Kod $dve.Telo) -eq 'taxonomy.slug_taken') `
    ('kod: ' + $dve.Kod + ' ' + (Kod $dve.Telo))

$trieneNaMarka = Zayavka ($api + '/api/brands/' + $idParva) 'DELETE' $null $token

Otchet '13. Marka sas serii ne se trie' `
    ($trieneNaMarka.Kod -eq 409 -and (Kod $trieneNaMarka.Telo) -eq 'brand.has_series') `
    ('kod: ' + $trieneNaMarka.Kod + ' ' + (Kod $trieneNaMarka.Telo))

$stranica = Zayavka ($api + '/api/brands?search=' + $PREFIKS + '&sort=name&pageSize=1&page=2') 'GET' $null $token
$vtoriyat = ''
if ($stranica.Kod -eq 200) {
    $razbrano = $stranica.Telo | ConvertFrom-Json
    if ($razbrano.items.Count -gt 0) { $vtoriyat = [string]$razbrano.items[0].slug }
}

# Vtorata stranica po ime tryabva da e "beta": ako podredbata beshe v
# brauzara, servarat bi dal koyato i da e ot dvete.
Otchet '14. Podredbata e po servara i mezhdu stranicite' `
    ($vtoriyat -eq ($PREFIKS + 'marka-beta')) ('vtora stranica: ' + $vtoriyat)

$nepoznato = Zayavka ($api + '/api/brands?sort=nepoznato') 'GET' $null $token

Otchet '15. Nepoznato pole za podredba se otkazva' ($nepoznato.Kod -eq 400) `
    ('kod: ' + $nepoznato.Kod)

# --- Tagove --------------------------------------------------------------

function SazdayTag([string]$vid, [string]$ime, [string]$slug) {
    $telo = @{ kind = $vid; name = $ime; slug = $slug } | ConvertTo-Json -Compress

    return Zayavka ($api + '/api/tags') 'POST' $telo $token
}

$povod = SazdayTag 'Occasion' ($PREFIKS + 'koleda') ($PREFIKS + 'koleda')
$etiket = SazdayTag 'Free' ($PREFIKS + 'koleda') ($PREFIKS + 'koleda')

$adresNaPovoda = ''
$adresNaEtiketa = 'nyama'
if ($povod.Kod -eq 201) { $adresNaPovoda = [string]($povod.Telo | ConvertFrom-Json).url }
if ($etiket.Kod -eq 201) {
    $stoynost = ($etiket.Telo | ConvertFrom-Json).url
    if ($null -eq $stoynost) { $adresNaEtiketa = 'null' }
}

Otchet '16. Edin adres pod dva vida taga e pozvolen' `
    ($povod.Kod -eq 201 -and $etiket.Kod -eq 201) `
    ('kodove: ' + $povod.Kod + '/' + $etiket.Kod)

Otchet '17. Vidat e v adresa, a svobodniyat etiket e bez adres' `
    ($adresNaPovoda -eq ('/podaraci/povod/' + $PREFIKS + 'koleda') -and $adresNaEtiketa -eq 'null') `
    ('povod: ' + $adresNaPovoda + ', etiket: ' + $adresNaEtiketa)

$nepoznatVid = SazdayTag 'Nesteshtestvuvasht' ($PREFIKS + 'greshen') ($PREFIKS + 'greshen')

Otchet '18. Nepoznat vid tag se otkazva' ($nepoznatVid.Kod -eq 400) ('kod: ' + $nepoznatVid.Kod)

# --- Menyuto na vitrinata ------------------------------------------------

# Bez token: menyuto se chete ot vseki posetitel.
$menu = Zayavka ($api + '/api/navigation/menu')
$imaKoren = $false
$imaSkrita = $false

if ($menu.Kod -eq 200) {
    $vhodove = $menu.Telo | ConvertFrom-Json

    foreach ($red in $vhodove) {
        if ($red.id -eq ($PREFIKS + 'koren')) { $imaKoren = $true }
        if ($red.id -eq ($PREFIKS + 'skrita')) { $imaSkrita = $true }
    }
}

Otchet '19. Menyuto bez token vrashta istinskite kategorii' `
    ($menu.Kod -eq 200 -and $imaKoren) ('kod: ' + $menu.Kod + ', ima koren: ' + $imaKoren)

$skrita = SazdayKategoriya ($PREFIKS + 'skrita') ($PREFIKS + 'skrita') $null
$idSkrita = ''
if ($skrita.Kod -eq 201) { $idSkrita = ($skrita.Telo | ConvertFrom-Json).id }

$telo = @{ name = $PREFIKS + 'skrita'; slug = $PREFIKS + 'skrita'; isActive = $true; showInMenu = $false } |
    ConvertTo-Json -Compress

Zayavka ($api + '/api/categories/' + $idSkrita) 'PUT' $telo $token | Out-Null

$menu = Zayavka ($api + '/api/navigation/menu')
$imaSkrita = $false

if ($menu.Kod -eq 200) {
    foreach ($red in ($menu.Telo | ConvertFrom-Json)) {
        if ($red.id -eq ($PREFIKS + 'skrita')) { $imaSkrita = $true }
    }
}

Otchet '20. Skritata kategoriya ne e v menyuto' (-not $imaSkrita) ('namerena: ' + $imaSkrita)

# --- Bild ---------------------------------------------------------------

Push-Location (Join-Path $koren 'backend')
$bild = & dotnet build --nologo -v quiet 2>&1
$bildOk = $LASTEXITCODE -eq 0
Pop-Location

Otchet '21. Bekendat se bildva bez predupreghdeniya' $bildOk `
    (($bild | Select-Object -Last 3) -join ' ')

Push-Location (Join-Path $koren 'frontend\admin')
$tipove = & npx tsc --noEmit 2>&1
$tipoveOk = $LASTEXITCODE -eq 0
Pop-Location

Otchet '22. Tipovete na panela sa chisti' $tipoveOk `
    (($tipove | Select-Object -First 3) -join ' ')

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

Otchet '23. Nyama dumi sas smeseni azbuki' ($smeseni.Count -eq 0) `
    ('namereni: ' + $smeseni.Count)

if ($smeseni.Count -gt 0) {
    foreach ($nahodka in $smeseni | Select-Object -First 20) {
        Write-Host ('       ' + $nahodka) -ForegroundColor DarkGray
    }
}

# --- Dokumentaciya ------------------------------------------------------

$dokumenti = @(
    @{ Pat = 'docs\api.md'; Dumi = @('/api/categories', '/api/brands', '/api/tags') },
    @{ Pat = 'docs\erd.md'; Dumi = @('Categories', 'ProductSeries', 'UrlRedirects') },
    @{ Pat = 'docs\dnevnik.md'; Dumi = @('etap-03-taksonomiya', 'etap-03') },
    @{ Pat = 'docs\plan.md'; Dumi = @('etap-03-taksonomiya', 'etap-03') }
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

Otchet '24. Dokumentaciyata e dopalnena za Etap 3' ($lipsvashti.Count -eq 0) `
    ($lipsvashti -join '; ')

# --- Pochistvane sled sebe si -------------------------------------------

PochistiKategorii @($SLUG_PISALKI, $SLUG_SHTARKEL)
PochistiMarki
PochistiTagove

$ostatak = (Splesni (Darvoto) 0) | Where-Object { $_.Slug.StartsWith($PREFIKS) }

Otchet '25. Skriptat se pochisti sled sebe si' ($ostatak.Count -eq 0) `
    ('ostanali: ' + $ostatak.Count)

# --- Kray ---------------------------------------------------------------

Write-Host ''
$cvyat = 'Green'
if ($script:uspeh -ne $script:obshto) { $cvyat = 'Red' }
Write-Host ('Rezultat: ' + $script:uspeh + ' ot ' + $script:obshto) -ForegroundColor $cvyat
Write-Host ''

if ($script:uspeh -ne $script:obshto) { exit 1 }
