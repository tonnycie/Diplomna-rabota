# Proveryava kriteriite za gotovnost na Etap 2 (mediyna biblioteka, F1.3).
# Pushta se ot korena na hranilishteto:  .\tools\proverka-etap-02.ps1
# Predi tova tryabva da varvi API-to:    .\tools\start.ps1
#
# Saobshteniyata sa na latinica narochno: Windows PowerShell 5.1 chete .ps1
# sas sistemnata kodova stranica i kirilica v niz bez BOM chupi razbora.
#
# Skriptat NE dublira integracionnite testove - tyah gi puska `dotnet test`
# i tam vsyako pravilo e provereno sreshtu TestServer. Tuk se proveryava
# samo onova, koeto TestServer NE mozhe:
#
#   * Istinskiyat tavan na Kestrel. V testovete [RequestSizeLimit] se
#     propuska s predupreghdenie ("This server does not support the
#     IHttpMaxRequestBodySizeFeature") - tam prosto go nyama. Dali
#     petnaysette megabayta se spazvat naistina, se vizhda samo tuk.
#   * Zaglavkite za keshirane po istinski HTTP, zaedno s 304.
#   * Che hranilishteto e izvan wwwroot i faylovete ne se dostigat pryamo.
#   * Bildat, tipovete na frontenda i azbukite v izhodniya kod.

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
        [string]$token = $null,
        [hashtable]$dopalnitelni = $null
    )

    $zaglavki = @{ Accept = 'application/json' }
    if ($token) { $zaglavki['Authorization'] = 'Bearer ' + $token }

    if ($dopalnitelni) {
        foreach ($klyuch in $dopalnitelni.Keys) { $zaglavki[$klyuch] = $dopalnitelni[$klyuch] }
    }

    $parametri = @{
        Uri             = $adres
        Method          = $metod
        Headers         = $zaglavki
        UseBasicParsing = $true
        TimeoutSec      = 60
    }

    if ($telo) {
        $parametri['Body'] = $telo
        $parametri['ContentType'] = 'application/json'
    }

    try {
        $o = Invoke-WebRequest @parametri

        return [pscustomobject]@{
            Kod      = [int]$o.StatusCode
            Vid      = [string]$o.Headers['Content-Type']
            Kesh     = [string]$o.Headers['Cache-Control']
            Etag     = [string]$o.Headers['ETag']
            Sniffing = [string]$o.Headers['X-Content-Type-Options']
            Dalzhina = [int]$o.RawContentLength
            Telo     = [string]$o.Content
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

            return [pscustomobject]@{
                Kod      = [int]$otg.StatusCode
                Vid      = [string]$otg.ContentType
                Kesh     = ''
                Etag     = ''
                Sniffing = ''
                Dalzhina = 0
                Telo     = $tyalo
            }
        }

        return [pscustomobject]@{
            Kod = 0; Vid = ''; Kesh = ''; Etag = ''; Sniffing = ''; Dalzhina = 0
            Telo = $_.Exception.Message
        }
    }
}

# Kachvane na multipart. Invoke-WebRequest -Form iska PowerShell 6+, zatova
# tyaloto se sglobyava na raka: taka skriptat varvi i na Windows PowerShell
# 5.1, koeto e podrazbirashtoto se na Windows.
function Kachi {
    param(
        [byte[]]$sadarzhanie,
        [string]$ime,
        [string]$tip,
        [string]$token
    )

    $granica = 'Granica' + [Guid]::NewGuid().ToString('N')
    $nov = [char]13 + [char]10

    $nachalo = '--' + $granica + $nov +
        'Content-Disposition: form-data; name="file"; filename="' + $ime + '"' + $nov +
        'Content-Type: ' + $tip + $nov + $nov

    $kray = $nov + '--' + $granica + '--' + $nov

    # Latin1 pazi baytovete edin kam edin: vsyaka drug kodirovka bi
    # prekodirala snimkata i podpisat na fayla shteshe da se razvali.
    $latin = [Text.Encoding]::GetEncoding('ISO-8859-1')

    $potok = New-Object System.IO.MemoryStream
    $pisatel = New-Object System.IO.BinaryWriter($potok)

    $pisatel.Write($latin.GetBytes($nachalo))
    $pisatel.Write($sadarzhanie)
    $pisatel.Write($latin.GetBytes($kray))
    $pisatel.Flush()

    $telo = $potok.ToArray()
    $pisatel.Dispose()

    $zaglavki = @{
        Accept        = 'application/json'
        Authorization = 'Bearer ' + $token
    }

    try {
        $o = Invoke-WebRequest -Uri ($api + '/api/media') -Method POST `
            -Headers $zaglavki -UseBasicParsing -TimeoutSec 120 `
            -ContentType ('multipart/form-data; boundary=' + $granica) -Body $telo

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

# Testova snimka: JPEG 320x240, vgraden tuk, za da nyama nuzhda ot fayl
# otvan. Pri vsyako puskane poluchava razlichni 16 bayta SLED markera FFD9.
# JPEG dekoderite spirat na FFD9 i gi ignorirat, no SHA-256 na fayla se
# smenya - inache vtoroto puskane na skripta shte udari dedublikaciyata
# (reshenie R16) i shte poluchi stariya zapis vmesto nov.
$VGRADENA =
    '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' +
    '1cqYYqGDWkqYYqGDVyiGGGJ1cr//2Q=='

function TestovaSnimka {
    $osnova = [Convert]::FromBase64String($VGRADENA)
    $sol = New-Object byte[] 16

    for ($i = 0; $i -lt 16; $i++) { $sol[$i] = [byte](Get-Random -Maximum 256) }

    $vsichko = New-Object byte[] ($osnova.Length + 16)
    [Array]::Copy($osnova, 0, $vsichko, 0, $osnova.Length)
    [Array]::Copy($sol, 0, $vsichko, $osnova.Length, 16)

    return $vsichko
}

Write-Host ''
Write-Host 'Proverka na Etap 2 - mediyna biblioteka' -ForegroundColor Cyan
Write-Host ''

$jiv = Zayavka ($api + '/health')

if ($jiv.Kod -eq 0) {
    Write-Host 'API-to ne otgovarya na 7114. Pusni .\tools\start.ps1 i opitaj pak.' -ForegroundColor Red
    exit 1
}

Otchet '1. /health vrashta Healthy' ($jiv.Kod -eq 200 -and $jiv.Telo -match 'Healthy') $jiv.Telo

Write-Host ''
Write-Host 'Vsichki testovi profili sa sas sashtata parola (vzh. DbSeeder).' -ForegroundColor DarkGray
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

# --- Kachvane ------------------------------------------------------------

$snimka = TestovaSnimka
$kacheno = Kachi $snimka 'proverka-etap-02.jpg' 'image/jpeg' $token

$id = ''
$sha = ''
$versii = @()

if ($kacheno.Kod -eq 201) {
    $danni = $kacheno.Telo | ConvertFrom-Json
    $id = $danni.media.id
    $sha = $danni.media.sha256
    $versii = @($danni.media.renditions)
}

Otchet '2. Kachvaneto na snimka vrashta 201 i zapis' `
    ($kacheno.Kod -eq 201 -and $id.Length -gt 10 -and $versii.Count -ge 2) `
    ($kacheno.Kod.ToString() + ' versii: ' + $versii.Count)

if (-not $id) {
    Write-Host 'Bez kachen fayl ostalnite proverki nyama kakvo da proveryavat.' -ForegroundColor Red
    Write-Host ('       ' + $kacheno.Telo) -ForegroundColor DarkGray
    exit 1
}

# Snimkata e 320 piksela shiroka: thumb (160) e po-malak, card (400) veche
# pokriva celiya original i obhozhdaneto spira tam.
$imena = ($versii | ForEach-Object { $_.variant }) -join ','

Otchet '3. Pravyat se samo nuzhnite versii (thumb,card)' ($imena -eq 'thumb,card') $imena

# --- Dedublikaciya po hesh (reshenie R16) --------------------------------

$vtoro = Kachi $snimka 'sashtata-snimka.jpg' 'image/jpeg' $token
$vtoroId = ''
$veche = $false

if ($vtoro.Kod -eq 200) {
    $danni = $vtoro.Telo | ConvertFrom-Json
    $vtoroId = $danni.media.id
    $veche = [bool]$danni.alreadyExisted
}

Otchet '4. Vtoroto kachvane vrashta 200 i sashtiya zapis' `
    ($vtoro.Kod -eq 200 -and $veche -and $vtoroId -eq $id) `
    ($vtoro.Kod.ToString() + ' alreadyExisted: ' + $veche)

# --- Tavanat na Kestrel --------------------------------------------------

# Tova e glavnata prichina tozi skript da sashtestvuva. V integracionnite
# testove [RequestSizeLimit] se propuska - TestServer nyama feature-a - i
# tavanat ostava neproveren.
#
# Proverkata e dvustranna, i to narochno. Samo "golyam fayl se otkazva" bi
# minavala i ako sarvarat otkazva VSYAKO kachvane po kakvato i da e druga
# prichina. Zatova se pravyat dve zayavki:
#
#   14 MB  ->  tryabva da MINE tavana i da padne po SADARZHANIE (415),
#              zashtoto sa sluchayni baytove s podpis na JPEG, no bez snimka
#   16 MB  ->  ne tryabva da mine tavana
#
# Edinstveno dvete zaedno kazvat, che tavanat e TOCHNO mezhdu tyah.
#
# Pri 16 MB otgovorat ne e vinagi 413. Kestrel vrashta 413 i zatvarya
# vrazkata, no klientat v tozi moment vse oshte izprashta tyaloto i ne
# stiga da prochete otgovora - Invoke-WebRequest togava dava prekratena
# vrazka (kod 0). I dvata izhoda znachat edno i sashto: tyaloto ne e bilo
# prieto. Zatova sled tyah se proveryava i che sarvarat e zhiv - otkazal e
# narochno, a ne e padnal.

function GolyamFayl([int]$megabayta) {
    $baytove = New-Object byte[] ($megabayta * 1024 * 1024)

    # Podpis na JPEG v nachaloto: taka otkazat e po RAZMER ili po
    # SADARZHANIE, a ne zashtoto podpisat ne se e poznal.
    $baytove[0] = 0xFF; $baytove[1] = 0xD8; $baytove[2] = 0xFF; $baytove[3] = 0xE0

    return $baytove
}

Write-Host '       (kachva 14 i 16 MB - otnema nyakolko sekundi)' -ForegroundColor DarkGray

$podTavana = Kachi (GolyamFayl 14) 'pod-tavana.jpg' 'image/jpeg' $token

# 415: minal e tavana i e padnal pri dekodiraneto. Imenno tova dokazva, che
# tavanat ne otkazva vsichko naslyapo.
Otchet '5. Fayl pod tavana stiga do dekodera' `
    ($podTavana.Kod -eq 415) ('poluchen kod: ' + $podTavana.Kod)

$prekalen = Kachi (GolyamFayl 16) 'prekaleno-golyam.jpg' 'image/jpeg' $token
$zhivSled = Zayavka ($api + '/health')

Otchet '5a. Fayl nad 15 MB ne minava tavana' `
    (($prekalen.Kod -eq 413 -or $prekalen.Kod -eq 400 -or $prekalen.Kod -eq 0) `
        -and $zhivSled.Kod -eq 200) `
    ('kod: ' + $prekalen.Kod + ', /health sled nego: ' + $zhivSled.Kod)

# --- Otdavane ------------------------------------------------------------

# Bez token: snimkite na vitrinata tryabva da se vizhdat ot vseki.
$original = Zayavka ($api + '/media/' + $id)

Otchet '6. Originalat se otdava bez token' `
    ($original.Kod -eq 200 -and $original.Vid -match 'image/jpeg') `
    ($original.Kod.ToString() + ' ' + $original.Vid)

Otchet '7. Zaglavkite za kesh sa immutable i edna godina' `
    ($original.Kesh -match 'immutable' -and $original.Kesh -match '31536000') `
    $original.Kesh

Otchet '8. Otgovorat nosi X-Content-Type-Options: nosniff' `
    ($original.Sniffing -eq 'nosniff') $original.Sniffing

# Dvete versii na edin zapis imat edin i sasht SHA (toy e na originala),
# zatova ETag im se razlichava po imeto na varianta. Inache brauzar s
# izteglena miniatyura poluchava 304 za golyamata snimka.
$miniatyura = Zayavka ($api + '/media/' + $id + '/thumb')
$kartichka = Zayavka ($api + '/media/' + $id + '/card')

Otchet '9. Versiite se otdavat kato webp' `
    ($miniatyura.Kod -eq 200 -and $miniatyura.Vid -match 'image/webp') `
    ($miniatyura.Kod.ToString() + ' ' + $miniatyura.Vid)

Otchet '10. Dvete versii imat razlichni ETag' `
    ($miniatyura.Etag -ne '' -and $miniatyura.Etag -ne $kartichka.Etag) `
    ($miniatyura.Etag + ' / ' + $kartichka.Etag)

$povtorno = Zayavka ($api + '/media/' + $id + '/thumb') 'GET' $null $null `
    @{ 'If-None-Match' = $miniatyura.Etag }

Otchet '11. Vtoroto iskane s If-None-Match vrashta 304' ($povtorno.Kod -eq 304) `
    $povtorno.Kod.ToString()

# --- Prava i patishta ----------------------------------------------------

# Politikata e "mediya" - obedinenieto na "katalog" i "sadarzhanie": snimki
# iskat i produktat, i blog statiyata. No IZTRIVANETO iska "katalog", zashtoto
# maha fayla za vsichki, vklyuchitelno ot stranici, koito redaktorat ne vizhda.
Otchet '12. Redaktorat vizhda bibliotekata' `
    ((Zayavka ($api + '/api/media') 'GET' $null $tokenRedaktor).Kod -eq 200)

$iztrivaneOtRedaktor = Zayavka ($api + '/api/media/' + $id) 'DELETE' $null $tokenRedaktor

Otchet '12a. Redaktorat poluchava 403 za iztrivane' `
    ($iztrivaneOtRedaktor.Kod -eq 403) $iztrivaneOtRedaktor.Kod.ToString()

Otchet '13. Bez token bibliotekata vrashta 401' `
    ((Zayavka ($api + '/api/media')).Kod -eq 401)

# Reshenie R14: hranilishteto e IZVAN wwwroot. Ako nyakoy go premesti vatre,
# faylovete shte se dostigat pryamo i zapisite v bazata shte prestanat da sa
# edinstveniyat pat do sadarzhanieto.
#
# Proveryava se po diska, a ne s zayavka: zayavka kam /storage/ vrashta 404 i
# kogato papkata e vatre v wwwroot - prosto zashtoto koren na papka ne se
# izbroyava. Taka proverkata bi minavala i sled premestvaneto.
#
# Ot R182 papkata e storage\media. Staroto ime media-store se tarsi v wwwroot,
# za da ne ostane tam zabraveno kopie.
$papkaApi = Join-Path $koren 'backend\src\Pero.Api'
$hranilishte = Join-Path $papkaApi 'storage\media'
$vWwwroot = @('storage', 'media-store') |
    Where-Object { Test-Path (Join-Path $papkaApi ('wwwroot\' + $_)) }

Otchet '14. Hranilishteto e izvan wwwroot' `
    ((Test-Path $hranilishte) -and -not $vWwwroot) `
    ('storage\media: ' + (Test-Path $hranilishte) + ', v wwwroot: ' + [bool]$vWwwroot)

# Patyat na diska idva ot bazata po id, ne ot adresa - znachi v adresa
# nyama kakvo da se obhozhda. Marshrutat iska guid i vsichko drugo pada
# predi da stigne do kontrolera.
$obhozhdane = Zayavka ($api + '/media/appsettings.json')

Otchet '15. Adresat iska guid, a ne ime na fayl' ($obhozhdane.Kod -eq 404) `
    $obhozhdane.Kod.ToString()

# --- Pochistvane --------------------------------------------------------

# Iztriva se nakraya: bez tova vsyako puskane na skripta ostavya fayl v
# bibliotekata i sled desetina puskaniya reshetkata e pulna sas smet.
$iztrito = Zayavka ($api + '/api/media/' + $id) 'DELETE' $null $token

Otchet '16. Iztrivaneto mahva zapisa' `
    ($iztrito.Kod -eq 204 -and (Zayavka ($api + '/media/' + $id)).Kod -eq 404) `
    $iztrito.Kod.ToString()

# --- Bild ---------------------------------------------------------------

Push-Location (Join-Path $koren 'backend')
$bild = & dotnet build --nologo -v quiet 2>&1
$bildOk = $LASTEXITCODE -eq 0
Pop-Location

Otchet '17. Bekendat se bildva bez predupreghdeniya' $bildOk `
    (($bild | Select-Object -Last 3) -join ' ')

Push-Location (Join-Path $koren 'frontend\admin')
$tipove = & npx tsc --noEmit 2>&1
$tipoveOk = $LASTEXITCODE -eq 0
Pop-Location

Otchet '18. Tipovete na panela sa chisti' $tipoveOk `
    (($tipove | Select-Object -First 3) -join ' ')

# --- Azbuki -------------------------------------------------------------

# Duma, v koyato ima znaci i ot dvete azbuki, e vinagi greshka: izglezhda
# verno i ne se kompilira, ili po-losho - kompilira se i ne se nameri
# nikoga. V Etap 1 i 2 tova se sluchi shest pati.
$smeseni = New-Object System.Collections.Generic.List[string]

$papki = @('backend\src', 'backend\tests', 'frontend\admin\src', 'frontend\shared\src')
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

                $imaLatinica = $duma -match '[A-Za-z]'
                $imaKirilica = $duma -match '[\u0400-\u04FF]'

                if ($imaLatinica -and $imaKirilica) {
                    $smeseni.Add($fayl.Name + ': ' + $duma)
                }
            }
        }
    }
}

Otchet '19. Nyama dumi sas smeseni azbuki' ($smeseni.Count -eq 0) `
    ('namereni: ' + $smeseni.Count)

if ($smeseni.Count -gt 0) {
    foreach ($nahodka in $smeseni | Select-Object -First 20) {
        Write-Host ('       ' + $nahodka) -ForegroundColor DarkGray
    }
}

# --- Dokumentaciya ------------------------------------------------------

$dokumenti = @(
    @{ Pat = 'docs\api.md'; Dumi = @('/api/media', '/media/') },
    @{ Pat = 'docs\erd.md'; Dumi = @('MediaAssets', 'MediaRenditions') },
    @{ Pat = 'docs\dnevnik.md'; Dumi = @('etap-02-mediya', 'etap-02') },
    @{ Pat = 'docs\plan.md'; Dumi = @('etap-02-mediya', 'etap-02') }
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

Otchet '20. Dokumentaciyata e dopalnena za Etap 2' ($lipsvashti.Count -eq 0) `
    ($lipsvashti -join '; ')

# --- Kray ---------------------------------------------------------------

Write-Host ''
$cvyat = 'Green'
if ($script:uspeh -ne $script:obshto) { $cvyat = 'Red' }
Write-Host ('Rezultat: ' + $script:uspeh + ' ot ' + $script:obshto) -ForegroundColor $cvyat
Write-Host ''

if ($script:uspeh -ne $script:obshto) { exit 1 }
