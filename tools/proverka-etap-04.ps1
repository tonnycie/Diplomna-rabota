# Proveryava kriteriite za gotovnost na Etap 4 (atributi i variacii, F2.1).
# Pushta se ot korena na hranilishteto:  .\tools\proverka-etap-04.ps1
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
# vsichko, koeto sazdava, nosi `p04` v imeto ili v adresa. Taka vtoriyat pusk
# ne pada s "zaet adres" - pouka ot Etap 2.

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

function Duma([int[]]$kodove) {
    return -join ($kodove | ForEach-Object { [char]$_ })
}

function Json($obekt) {
    return ($obekt | ConvertTo-Json -Compress -Depth 6)
}

# --- Vhod ---------------------------------------------------------------

Write-Host ''
Write-Host 'Etap 4 - atributi i variacii' -ForegroundColor Cyan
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

$IME_PERO = Duma @(0x0414, 0x0435, 0x0431, 0x0435, 0x043B, 0x0438, 0x043D, 0x0430, 0x0020, 0x043D, 0x0430, 0x0020, 0x043F, 0x0435, 0x0440, 0x043E, 0x0442, 0x043E, 0x0020, 0x0070, 0x0030, 0x0034)
$IME_CVYAT = Duma @(0x0426, 0x0432, 0x044F, 0x0442, 0x0020, 0x0438, 0x0020, 0x043F, 0x043E, 0x043A, 0x0440, 0x0438, 0x0442, 0x0438, 0x0435, 0x0020, 0x0070, 0x0030, 0x0034)
$IME_TEGLO = Duma @(0x0422, 0x0435, 0x0433, 0x043B, 0x043E, 0x0020, 0x0070, 0x0030, 0x0034)
$IME_GRAVIRANE = Duma @(0x0413, 0x0440, 0x0430, 0x0432, 0x0438, 0x0440, 0x0430, 0x043D, 0x0435, 0x0020, 0x0070, 0x0030, 0x0034)
$IME_VTORI = Duma @(0x0412, 0x0442, 0x043E, 0x0440, 0x0438, 0x0020, 0x0441, 0x043F, 0x0438, 0x0441, 0x044A, 0x043A, 0x0020, 0x0070, 0x0030, 0x0034)
$IME_STAB = Duma @(0x0441, 0x0442, 0x044A, 0x0431, 0x0020, 0x2014, 0x0020, 0x0448, 0x0438, 0x0440, 0x043E, 0x043A, 0x043E, 0x0020, 0x043D, 0x0430, 0x0434, 0x043E, 0x043B, 0x0443)
$IME_CHEREN_ZLATO = Duma @(0x0427, 0x0435, 0x0440, 0x0435, 0x043D, 0x0020, 0x043B, 0x0430, 0x043A, 0x0020, 0x0438, 0x0020, 0x0437, 0x043B, 0x0430, 0x0442, 0x043E)
$IME_PISALKI = Duma @(0x041F, 0x0438, 0x0441, 0x0430, 0x043B, 0x043A, 0x0438, 0x0020, 0x0441, 0x0020, 0x043F, 0x0435, 0x0440, 0x043E, 0x0020, 0x0070, 0x0030, 0x0034)
$IME_LAMY = Duma @(0x004C, 0x0061, 0x006D, 0x0079, 0x0020, 0x0070, 0x0030, 0x0034)
$IME_GRUPA = Duma @(0x041F, 0x0438, 0x0441, 0x0430, 0x043D, 0x0435, 0x0020, 0x0070, 0x0030, 0x0034)
$POMOSHT_PERO = Duma @(0x0045, 0x0046, 0x0020, 0x0435, 0x0020, 0x043D, 0x0430, 0x0439, 0x002D, 0x0442, 0x044A, 0x043D, 0x043A, 0x043E, 0x0442, 0x043E, 0x002C, 0x0020, 0x0042, 0x0020, 0x2014, 0x0020, 0x043D, 0x0430, 0x0439, 0x002D, 0x0448, 0x0438, 0x0440, 0x043E, 0x043A, 0x043E, 0x0442, 0x043E, 0x002E, 0x0020, 0x0421, 0x0442, 0x044A, 0x0431, 0x0020, 0x043F, 0x0435, 0x0440, 0x043E, 0x0442, 0x043E, 0x0020, 0x043F, 0x0438, 0x0448, 0x0435, 0x0020, 0x0448, 0x0438, 0x0440, 0x043E, 0x043A, 0x043E, 0x0020, 0x043D, 0x0430, 0x0434, 0x043E, 0x043B, 0x0443, 0x002E)
$POMOSHT_CVYAT = Duma @(0x041F, 0x044A, 0x0440, 0x0432, 0x0438, 0x044F, 0x0442, 0x0020, 0x0446, 0x0432, 0x044F, 0x0442, 0x0020, 0x0435, 0x0020, 0x043B, 0x0430, 0x043A, 0x044A, 0x0442, 0x002C, 0x0020, 0x0432, 0x0442, 0x043E, 0x0440, 0x0438, 0x044F, 0x0442, 0x0020, 0x2014, 0x0020, 0x043E, 0x0431, 0x043A, 0x043E, 0x0432, 0x044A, 0x0442, 0x002E)
$POMOSHT_OBSHT = Duma @(0x041A, 0x0430, 0x043A, 0x0432, 0x043E, 0x0020, 0x0437, 0x043D, 0x0430, 0x0447, 0x0438, 0x0020, 0x0442, 0x043E, 0x0432, 0x0430, 0x0020, 0x0441, 0x0432, 0x043E, 0x0439, 0x0441, 0x0442, 0x0432, 0x043E, 0x0020, 0x0437, 0x0430, 0x0020, 0x043A, 0x0443, 0x043F, 0x0443, 0x0432, 0x0430, 0x0447, 0x0430, 0x002E)

# --- Pochistvane --------------------------------------------------------

$PREFIKS = 'p04'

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

    # Ot nay-dalbokite nagore: kategoriya s deca ne se trie (R24).
    foreach ($red in ($zaTriene | Sort-Object -Property Nivo -Descending)) {
        Zayavka ($api + '/api/categories/' + $red.Id) 'DELETE' $null $token | Out-Null
    }
}

function PochistiAtributi {
    $otg = Zayavka ($api + '/api/attributes?search=' + $PREFIKS + '&pageSize=100') 'GET' $null $token

    if ($otg.Kod -ne 200) { return }

    # Stoynostite si otivat s atributa (kaskada) - ne se triyat pootdelno.
    foreach ($atribut in ($otg.Telo | ConvertFrom-Json).items) {
        Zayavka ($api + '/api/attributes/' + $atribut.id) 'DELETE' $null $token | Out-Null
    }
}

function PochistiGrupi {
    $otg = Zayavka ($api + '/api/attribute-groups') 'GET' $null $token

    if ($otg.Kod -ne 200) { return }

    foreach ($grupa in ($otg.Telo | ConvertFrom-Json)) {
        if ($grupa.name -match $PREFIKS) {
            Zayavka ($api + '/api/attribute-groups/' + $grupa.id) 'DELETE' $null $token | Out-Null
        }
    }
}

PochistiKategorii
PochistiAtributi
PochistiGrupi

# --- Atribut s rechnik --------------------------------------------------

function SazdayAtribut($telo) {
    return Zayavka ($api + '/api/attributes') 'POST' (Json $telo) $token
}

function SazdayStoynost([string]$atributId, $telo) {
    return Zayavka ($api + '/api/attributes/' + $atributId + '/values') 'POST' (Json $telo) $token
}

function Atribut([string]$id) {
    $otg = Zayavka ($api + '/api/attributes/' + $id) 'GET' $null $token

    if ($otg.Kod -ne 200) { return $null }

    return ($otg.Telo | ConvertFrom-Json)
}

$pero = SazdayAtribut @{
    name          = $IME_PERO
    slug          = 'p04-pero'
    inputKind     = 'Select'
    isVariantAxis = $true
    isFilterable  = $true
    helpText      = $POMOSHT_PERO
}

$peroId = ''
if ($pero.Kod -eq 201) { $peroId = ($pero.Telo | ConvertFrom-Json).id }

Otchet '1. Atribut "Debelina na peroto" se sazdava kato os i filtar' `
    ($pero.Kod -eq 201 -and $peroId -ne '') `
    ($pero.Kod.ToString() + ' ' + $pero.Telo)

if (-not $peroId) {
    Write-Host 'Bez atribut ostalnite proverki nyama kak da varvyat.' -ForegroundColor Red
    Write-Host ''
    Write-Host ('Rezultat: ' + $script:uspeh + ' ot ' + $script:obshto) -ForegroundColor Red
    exit 1
}

# Narochno v azbuchen red na dobavyane, za da se vidi posle, che podredbata
# ne idva ot neya.
$stoynosti = @(
    @{ name = 'B - shiroko'; shortLabel = 'B'; slug = 'p04-b' },
    @{ name = 'BB - mnogo shiroko'; shortLabel = 'BB'; slug = 'p04-bb' },
    @{ name = 'EF - izvantanko'; shortLabel = 'EF'; slug = 'p04-ef' },
    @{ name = 'F - tanko'; shortLabel = 'F'; slug = 'p04-f' },
    @{ name = 'M - sredno'; shortLabel = 'M'; slug = 'p04-m' },
    @{ name = $IME_STAB; shortLabel = 'ST'; slug = 'p04-stab' }
)

$idPoEtiket = @{}
$vsichkiSazdadeni = $true

foreach ($stoynost in $stoynosti) {
    $otg = SazdayStoynost $peroId $stoynost

    if ($otg.Kod -eq 201) {
        $sazdadena = $otg.Telo | ConvertFrom-Json
        $idPoEtiket[$sazdadena.shortLabel] = $sazdadena.id
    }
    else {
        $vsichkiSazdadeni = $false
    }
}

Otchet '2. Shestte stoynosti na peroto se sazdavat' `
    ($vsichkiSazdadeni -and $idPoEtiket.Count -eq 6) `
    ('sazdadeni: ' + $idPoEtiket.Count)

$redPoDebelina = @('EF', 'F', 'M', 'B', 'BB', 'ST')
$podredba = Zayavka ($api + '/api/attributes/' + $peroId + '/values/reorder') 'POST' `
    (Json @{ ids = @($redPoDebelina | ForEach-Object { $idPoEtiket[$_] }) }) $token

$sledPodredba = Atribut $peroId
$etiketi = @()
if ($sledPodredba) { $etiketi = @($sledPodredba.values | ForEach-Object { $_.shortLabel }) }

Otchet '3. Podredbata e po debelina, ne po azbuka' `
    ($podredba.Kod -eq 204 -and (($etiketi -join ',') -eq ($redPoDebelina -join ','))) `
    ('poluchen red: ' + ($etiketi -join ','))

Otchet '4. Pomoshtniyat tekst se vrashta s atributa' `
    ($null -ne $sledPodredba -and $sledPodredba.helpText -eq $POMOSHT_PERO) `
    ('dalzhina: ' + $(if ($sledPodredba) { ($sledPodredba.helpText).Length } else { 0 }))

Otchet '5. Atribut bez grupa pak e filtar (kriteriy 8)' `
    ($null -ne $sledPodredba -and $null -eq $sledPodredba.attributeGroupId -and $sledPodredba.isFilterable) `
    ('grupa: ' + $(if ($sledPodredba) { $sledPodredba.attributeGroupId } else { '-' }))

# --- Dvucvetna mostra ---------------------------------------------------

$cvyat = SazdayAtribut @{
    name          = $IME_CVYAT
    slug          = 'p04-cvyat'
    inputKind     = 'Swatch'
    isVariantAxis = $true
    isFilterable  = $true
    helpText      = $POMOSHT_CVYAT
}

$cvyatId = ''
if ($cvyat.Kod -eq 201) { $cvyatId = ($cvyat.Telo | ConvertFrom-Json).id }

$mostra = $null
if ($cvyatId) {
    $otg = SazdayStoynost $cvyatId @{
        name       = $IME_CHEREN_ZLATO
        slug       = 'p04-cheren-zlato'
        swatchHex  = '#17181A'
        swatchHex2 = '#C3A049'
    }

    if ($otg.Kod -eq 201) { $mostra = $otg.Telo | ConvertFrom-Json }
}

Otchet '6. Mostrata nosi dva cvyata' `
    ($null -ne $mostra -and $mostra.swatchHex -eq '#17181A' -and $mostra.swatchHex2 -eq '#C3A049') `
    ('poluchena: ' + $(if ($mostra) { $mostra.swatchHex + ' ' + $mostra.swatchHex2 } else { '-' }))

$samoVtori = SazdayStoynost $cvyatId @{
    name       = 'Bez parvi cvyat p04'
    slug       = 'p04-bez-parvi'
    swatchHex2 = '#C3A049'
}

Otchet '7. Vtori cvyat bez parvi se otkazva' ($samoVtori.Kod -eq 400) `
    ($samoVtori.Kod.ToString() + ' ' + (Kod $samoVtori.Telo))

# --- Trite pravila za sachetaniyata -------------------------------------

$osOtTekst = SazdayAtribut @{
    name          = $IME_GRAVIRANE
    slug          = 'p04-gravirane-os'
    inputKind     = 'Text'
    isVariantAxis = $true
    isFilterable  = $false
    helpText      = $POMOSHT_OBSHT
}

Otchet '8. Os, koyato ne e spisak ili mostra, se otkazva' `
    ($osOtTekst.Kod -eq 400 -and (Kod $osOtTekst.Telo) -eq 'attribute.axis_requires_list') `
    ($osOtTekst.Kod.ToString() + ' ' + (Kod $osOtTekst.Telo))

$osBezPomosht = SazdayAtribut @{
    name          = $IME_VTORI
    slug          = 'p04-os-bez-pomosht'
    inputKind     = 'Select'
    isVariantAxis = $true
    isFilterable  = $false
    helpText      = $null
}

Otchet '9. Os bez pomoshten tekst se otkazva' `
    ($osBezPomosht.Kod -eq 400 -and (Kod $osBezPomosht.Telo) -eq 'attribute.help_required') `
    ($osBezPomosht.Kod.ToString() + ' ' + (Kod $osBezPomosht.Telo))

$filtarBezPomosht = SazdayAtribut @{
    name          = $IME_VTORI
    slug          = 'p04-filtar-bez-pomosht'
    inputKind     = 'Select'
    isVariantAxis = $false
    isFilterable  = $true
    helpText      = '   '
}

Otchet '10. Filtar bez pomoshten tekst se otkazva' `
    ($filtarBezPomosht.Kod -eq 400 -and (Kod $filtarBezPomosht.Telo) -eq 'attribute.help_required') `
    ($filtarBezPomosht.Kod.ToString() + ' ' + (Kod $filtarBezPomosht.Telo))

$edinicaNeChislo = SazdayAtribut @{
    name          = $IME_VTORI
    slug          = 'p04-edinica-ne-chislo'
    inputKind     = 'Select'
    isVariantAxis = $false
    isFilterable  = $true
    helpText      = $POMOSHT_OBSHT
    unit          = 'mm'
}

Otchet '11. Edinica pri nechislov atribut se otkazva' `
    ($edinicaNeChislo.Kod -eq 400 -and (Kod $edinicaNeChislo.Telo) -eq 'attribute.unit_not_allowed') `
    ($edinicaNeChislo.Kod.ToString() + ' ' + (Kod $edinicaNeChislo.Telo))

$teglo = SazdayAtribut @{
    name          = $IME_TEGLO
    slug          = 'p04-teglo'
    inputKind     = 'Number'
    isVariantAxis = $false
    isFilterable  = $true
    helpText      = $POMOSHT_OBSHT
    unit          = 'g'
}

$tegloId = ''
if ($teglo.Kod -eq 201) { $tegloId = ($teglo.Telo | ConvertFrom-Json).id }

Otchet '12. Chislov atribut s edinica se sazdava' `
    ($teglo.Kod -eq 201 -and $tegloId -ne '') `
    ($teglo.Kod.ToString() + ' ' + (Kod $teglo.Telo))

$stoynostVChislo = $null
if ($tegloId) {
    $stoynostVChislo = SazdayStoynost $tegloId @{ name = 'Sto grama p04'; slug = 'p04-sto' }
}

Otchet '13. Vid bez rechnik ne priema stoynosti' `
    ($null -ne $stoynostVChislo -and $stoynostVChislo.Kod -eq 400 `
        -and (Kod $stoynostVChislo.Telo) -eq 'attribute.values_not_allowed') `
    ($(if ($stoynostVChislo) { $stoynostVChislo.Kod.ToString() + ' ' + (Kod $stoynostVChislo.Telo) } else { '-' }))

# --- Adresi na stoynostite ----------------------------------------------

$sashtiyAdres = SazdayStoynost $peroId @{ name = 'Vtoro F p04'; slug = 'p04-f' }

Otchet '14. Dve stoynosti s edin adres pod edin atribut se otkazvat' `
    ($sashtiyAdres.Kod -eq 409 -and (Kod $sashtiyAdres.Telo) -eq 'taxonomy.slug_taken') `
    ($sashtiyAdres.Kod.ToString() + ' ' + (Kod $sashtiyAdres.Telo))

$sashtiyAdresDrugAtribut = SazdayStoynost $cvyatId @{ name = 'F pri cvyata p04'; slug = 'p04-f' }

Otchet '15. Sashtiyat adres pod drug atribut se pozvolyava' `
    ($sashtiyAdresDrugAtribut.Kod -eq 201) `
    ($sashtiyAdresDrugAtribut.Kod.ToString() + ' ' + (Kod $sashtiyAdresDrugAtribut.Telo))

# --- Smyana na vida pri veche vavedeni stoynosti ------------------------

$smyanaNaVid = Zayavka ($api + '/api/attributes/' + $peroId) 'PUT' (Json @{
        name          = $IME_PERO
        slug          = 'p04-pero'
        inputKind     = 'Number'
        isVariantAxis = $false
        isFilterable  = $true
        helpText      = $POMOSHT_PERO
        isActive      = $true
    }) $token

Otchet '16. Vidat ne se smenya, dokato ima stoynosti' `
    ($smyanaNaVid.Kod -eq 400 -and (Kod $smyanaNaVid.Telo) -eq 'attribute.has_values') `
    ($smyanaNaVid.Kod.ToString() + ' ' + (Kod $smyanaNaVid.Telo))

# --- Grupi --------------------------------------------------------------

$grupa = Zayavka ($api + '/api/attribute-groups') 'POST' (Json @{ name = $IME_GRUPA }) $token
$grupaId = ''
if ($grupa.Kod -eq 201) { $grupaId = ($grupa.Telo | ConvertFrom-Json).id }

$vGrupa = SazdayAtribut @{
    attributeGroupId = $grupaId
    name             = $IME_VTORI
    slug             = 'p04-v-grupa'
    inputKind        = 'Select'
    isVariantAxis    = $false
    isFilterable     = $true
    helpText         = $POMOSHT_OBSHT
}

$vGrupaTelo = $null
if ($vGrupa.Kod -eq 201) { $vGrupaTelo = $vGrupa.Telo | ConvertFrom-Json }

# Otdelna proverka, a ne premalchana stapka: parviyat pusk pokaza grupa,
# sazdadena s 200, i atributat sled neya padna s 400 za prazno ide. Otkazat
# tryabva da sochi mnyastoto si.
Otchet '17. Grupa se sazdava s 201' ($grupa.Kod -eq 201 -and $grupaId -ne '') `
    ($grupa.Kod.ToString() + ' ' + (Kod $grupa.Telo))

Otchet '18. Atribut vliza v grupa i grupata se vrashta s imeto si' `
    ($null -ne $vGrupaTelo -and $vGrupaTelo.attributeGroupId -eq $grupaId `
        -and $vGrupaTelo.groupName -eq $IME_GRUPA) `
    ($(if ($vGrupaTelo) { 'grupa: ' + $vGrupaTelo.groupName } else { $vGrupa.Kod.ToString() }))

$iztritaGrupa = Zayavka ($api + '/api/attribute-groups/' + $grupaId) 'DELETE' $null $token
$bezGrupa = -1
if ($iztritaGrupa.Kod -eq 200) { $bezGrupa = [int]($iztritaGrupa.Telo | ConvertFrom-Json) }

$sledGrupata = $null
if ($vGrupaTelo) { $sledGrupata = Atribut $vGrupaTelo.id }

Otchet '19. Iztritata grupa ostavya atributa bez grupa i vrashta broya' `
    ($bezGrupa -eq 1 -and $null -ne $sledGrupata -and $null -eq $sledGrupata.attributeGroupId) `
    ('vrashtan broy: ' + $bezGrupa)

# --- Vrazka kategoriya -> atributi --------------------------------------

function SazdayKategoriya([string]$ime, [string]$slug, $roditel) {
    $telo = @{ name = $ime; slug = $slug }
    if ($roditel) { $telo['parentId'] = $roditel }

    $otg = Zayavka ($api + '/api/categories') 'POST' (Json $telo) $token

    if ($otg.Kod -ne 201) { return '' }

    return ($otg.Telo | ConvertFrom-Json).id
}

function Filtri([string]$kategoriya) {
    $otg = Zayavka ($api + '/api/categories/' + $kategoriya + '/attributes') 'GET' $null $token

    if ($otg.Kod -ne 200) { return $null }

    return ($otg.Telo | ConvertFrom-Json)
}

function ZadayFiltri([string]$kategoriya, $vrazki) {
    return Zayavka ($api + '/api/categories/' + $kategoriya + '/attributes') 'PUT' `
        (Json @{ attributes = $vrazki }) $token
}

$pisalki = SazdayKategoriya $IME_PISALKI 'p04-pisalki' $null
$lamy = ''
if ($pisalki) { $lamy = SazdayKategoriya $IME_LAMY 'p04-lamy' $pisalki }

Otchet '20. Dvete kategorii za proverkata se sazdavat' `
    ($pisalki -ne '' -and $lamy -ne '') `
    ('pisalki: ' + $pisalki + ' lamy: ' + $lamy)

# V maketa peroto e pred cvyata: nego kupuvachat izbira parvo.
$parviPut = ZadayFiltri $pisalki @(
    @{ attributeId = $peroId; isCollapsed = $false },
    @{ attributeId = $cvyatId; isCollapsed = $false },
    @{ attributeId = $tegloId; isCollapsed = $true }
)

$sledParvi = $null
if ($parviPut.Kod -eq 200) { $sledParvi = $parviPut.Telo | ConvertFrom-Json }

$parviRed = @()
if ($sledParvi) { $parviRed = @($sledParvi.attributes | ForEach-Object { $_.attributeId }) }

Otchet '21. Kategoriyata poluchava filtri v izbran red' `
    ($parviPut.Kod -eq 200 -and (($parviRed -join ',') -eq (@($peroId, $cvyatId, $tegloId) -join ','))) `
    ('poluchen red: ' + ($parviRed -join ','))

$vtoriPut = ZadayFiltri $pisalki @(
    @{ attributeId = $cvyatId; isCollapsed = $true },
    @{ attributeId = $peroId; isCollapsed = $false }
)

$sledVtori = $null
if ($vtoriPut.Kod -eq 200) { $sledVtori = $vtoriPut.Telo | ConvertFrom-Json }

$vtoriRed = @()
if ($sledVtori) { $vtoriRed = @($sledVtori.attributes | ForEach-Object { $_.attributeId }) }

Otchet '22. Vtoriyat PUT smenya reda, bez da dublira' `
    ($vtoriPut.Kod -eq 200 -and $vtoriRed.Count -eq 2 `
        -and (($vtoriRed -join ',') -eq (@($cvyatId, $peroId) -join ','))) `
    ('poluchen red: ' + ($vtoriRed -join ',') + ' broy: ' + $vtoriRed.Count)

$svitost = $null
if ($sledVtori) { $svitost = $sledVtori.attributes[0].isCollapsed }

Otchet '23. Svitostta se pazi po red' ($svitost -eq $true) `
    ('parviyat svit: ' + $svitost)

$nepoznat = ZadayFiltri $pisalki @(
    @{ attributeId = [guid]::NewGuid().ToString(); isCollapsed = $false }
)

Otchet '24. Nepoznat atribut v spiska se otkazva' `
    ($nepoznat.Kod -eq 404 -and (Kod $nepoznat.Telo) -eq 'attribute.not_found') `
    ($nepoznat.Kod.ToString() + ' ' + (Kod $nepoznat.Telo))

$nefiltar = SazdayAtribut @{
    name          = $IME_GRAVIRANE
    slug          = 'p04-gravirane'
    inputKind     = 'Text'
    isVariantAxis = $false
    isFilterable  = $false
}

$nefiltarId = ''
if ($nefiltar.Kod -eq 201) { $nefiltarId = ($nefiltar.Telo | ConvertFrom-Json).id }

$nefiltarVrazka = ZadayFiltri $pisalki @(@{ attributeId = $nefiltarId; isCollapsed = $false })

Otchet '25. Atribut bez otmetka "filtar" ne stava filtar' `
    ($nefiltarVrazka.Kod -eq 400 -and (Kod $nefiltarVrazka.Telo) -eq 'attribute.not_filterable') `
    ($nefiltarVrazka.Kod.ToString() + ' ' + (Kod $nefiltarVrazka.Telo))

$dvaPati = ZadayFiltri $pisalki @(
    @{ attributeId = $peroId; isCollapsed = $false },
    @{ attributeId = $peroId; isCollapsed = $true }
)

Otchet '26. Edin atribut dva pati se otkazva' ($dvaPati.Kod -eq 400) `
    ($dvaPati.Kod.ToString() + ' ' + (Kod $dvaPati.Telo))

# Sled trite otkaza vrazkata na roditelya tryabva da e tochno onazi ot
# vtoriya PUT: otkazanata zayavka ne pipa nishto.
$sledOtkazite = Filtri $pisalki
$sledOtkaziteRed = @()
if ($sledOtkazite) { $sledOtkaziteRed = @($sledOtkazite.attributes | ForEach-Object { $_.attributeId }) }

Otchet '27. Otkazanite zayavki ne sa pipnali vrazkata' `
    (($sledOtkaziteRed -join ',') -eq (@($cvyatId, $peroId) -join ',')) `
    ('red: ' + ($sledOtkaziteRed -join ','))

$nasledeni = Filtri $lamy
$nasledeniRed = @()
if ($nasledeni) { $nasledeniRed = @($nasledeni.attributes | ForEach-Object { $_.attributeId }) }

Otchet '28. Podkategoriya bez svoi filtri nasledyava ot roditelya' `
    ($null -ne $nasledeni -and $nasledeni.inheritedFromCategoryId -eq $pisalki `
        -and (($nasledeniRed -join ',') -eq (@($cvyatId, $peroId) -join ','))) `
    ($(if ($nasledeni) { 'ot: ' + $nasledeni.inheritedFromCategoryId + ' red: ' + ($nasledeniRed -join ',') } else { '-' }))

ZadayFiltri $lamy @(@{ attributeId = $peroId; isCollapsed = $false }) | Out-Null

$svoi = Filtri $lamy

Otchet '29. Svoite filtri ne sa nasledeni' `
    ($null -ne $svoi -and $null -eq $svoi.inheritedFromCategoryId -and $svoi.attributes.Count -eq 1) `
    ($(if ($svoi) { 'ot: ' + $svoi.inheritedFromCategoryId + ' broy: ' + $svoi.attributes.Count } else { '-' }))

ZadayFiltri $lamy @() | Out-Null

$pakNasledeni = Filtri $lamy

Otchet '30. Prazen spisak vrashta kategoriyata kam nasledenite' `
    ($null -ne $pakNasledeni -and $pakNasledeni.inheritedFromCategoryId -eq $pisalki) `
    ($(if ($pakNasledeni) { 'ot: ' + $pakNasledeni.inheritedFromCategoryId } else { '-' }))

# --- Redaktorat ---------------------------------------------------------

$chete = Zayavka ($api + '/api/attributes?pageSize=5') 'GET' $null $tokenRedaktor
$pishe = Zayavka ($api + '/api/attributes') 'POST' (Json @{
        name          = $IME_VTORI
        slug          = 'p04-ot-redaktor'
        inputKind     = 'Select'
        isVariantAxis = $false
        isFilterable  = $true
        helpText      = $POMOSHT_OBSHT
    }) $tokenRedaktor

Otchet '31. Redaktorat chete atributite, no ne gi promenya' `
    ($chete.Kod -eq 200 -and $pishe.Kod -eq 403) `
    ('chete: ' + $chete.Kod + ' pishe: ' + $pishe.Kod)

$cheteFiltri = Zayavka ($api + '/api/categories/' + $pisalki + '/attributes') 'GET' $null $tokenRedaktor
$pisheFiltri = Zayavka ($api + '/api/categories/' + $pisalki + '/attributes') 'PUT' `
    (Json @{ attributes = @() }) $tokenRedaktor

Otchet '32. Redaktorat chete filtrite na kategoriya, no ne gi zadava' `
    ($cheteFiltri.Kod -eq 200 -and $pisheFiltri.Kod -eq 403) `
    ('chete: ' + $cheteFiltri.Kod + ' pishe: ' + $pisheFiltri.Kod)

# --- Pochistvane sled sebe si -------------------------------------------
# Tova e posledno po HTTP: sled nego API-to spira, za da mozhe bildat.

PochistiKategorii
PochistiAtributi
PochistiGrupi

$ostatakKategorii = (Splesni (Darvoto) 0) | Where-Object { $_.Slug.StartsWith($PREFIKS) }

$ostatakAtributi = @()
$posledna = Zayavka ($api + '/api/attributes?search=' + $PREFIKS + '&pageSize=100') 'GET' $null $token
if ($posledna.Kod -eq 200) { $ostatakAtributi = @(($posledna.Telo | ConvertFrom-Json).items) }

Otchet '33. Skriptat se pochisti sled sebe si' `
    ($ostatakKategorii.Count -eq 0 -and $ostatakAtributi.Count -eq 0) `
    ('kategorii: ' + $ostatakKategorii.Count + ' atributi: ' + $ostatakAtributi.Count)

# --- API-to spira ------------------------------------------------------
# Pero.Api darzhi DLL-ite na Domain, Application i Infrastructure i bildat
# pada s MSB3027, dokato varvi - tochno kakvoto kazva tools\test.ps1. Parviyat
# pusk na tozi skript go nauchi po trudniya nachin: shest "greshki", nito edna
# ot koda, i tridesetina integracionni testa, koito ne stignaha da se pusnat.
# Vsichki proverki po HTTP sa minali dotuk, znachi API-to veche ne e nuzhno.

Get-Process -Name Pero.Api -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 700

# --- Bild ---------------------------------------------------------------

Push-Location (Join-Path $koren 'backend')
$bild = & dotnet build --nologo -v quiet 2>&1
$bildOk = $LASTEXITCODE -eq 0
Pop-Location

Otchet '34. Bekendat se bildva bez predupreghdeniya' $bildOk `
    (($bild | Select-Object -Last 3) -join ' ')

Push-Location (Join-Path $koren 'frontend\admin')
$tipove = & npx tsc --noEmit 2>&1
$tipoveOk = $LASTEXITCODE -eq 0
Pop-Location

Otchet '35. Tipovete na panela sa chisti' $tipoveOk `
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

Otchet '36. Nyama dumi sas smeseni azbuki' ($smeseni.Count -eq 0) `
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

# Etap 3 svarshi s 340 testa. Kriteriy 11 iska poneh 40 novi.
Otchet '37. Testovete minavat i sa poneh 380' ($testoveOk -and $broy -ge 380) `
    ('minali: ' + $broy)

# --- Dokumentaciya ------------------------------------------------------

$dokumenti = @(
    @{ Pat = 'docs\api.md'; Dumi = @('/api/attributes', '/api/attribute-groups') },
    @{ Pat = 'docs\erd.md'; Dumi = @('Attributes', 'CategoryAttributes') },
    @{ Pat = 'docs\dnevnik.md'; Dumi = @('etap-04-atributi', 'etap-04') },
    @{ Pat = 'docs\plan.md'; Dumi = @('etap-04-atributi', 'etap-04') }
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

Otchet '38. Dokumentaciyata e dopalnena za Etap 4' ($lipsvashti.Count -eq 0) `
    ($lipsvashti -join '; ')

# --- Kray ---------------------------------------------------------------

Write-Host ''
$cvyatNaReda = 'Green'
if ($script:uspeh -ne $script:obshto) { $cvyatNaReda = 'Red' }
Write-Host ('Rezultat: ' + $script:uspeh + ' ot ' + $script:obshto) -ForegroundColor $cvyatNaReda
Write-Host 'API-to e spryano zaradi bilda. Pusni .\tools\start.ps1, ako shte probvash v brauzara.' -ForegroundColor DarkGray
Write-Host ''

if ($script:uspeh -ne $script:obshto) { exit 1 }
