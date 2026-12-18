#
# Pusni API-to (tools\start.ps1 ili dotnet run) i izpalni:
#   .\tools\proverka-etap-09.ps1
#
# Skriptat iska parolata na testovite profili, zashtoto vliza kato
# administrator, za da proveri granicata mezhdu sluzhitel i klient.
#   .\tools\proverka-etap-09.ps1 -Parola '...'
#
# Vsichko, koeto sazdava, nosi `p09` v imeyla, i se trie i PREDI, i SLED
# puska. Klientskite profili se triyat PREZ BAZATA, ne prez API-to: nyama
# krayna tochka, koyato trie klient, i tova e nAROCHNO - iztrivaneto na
# profil e pravo po GDPR i vliza v Etap 24 s celiya si obhvat (iznasyane na
# dannite, anonimizaciya na porachkite).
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

function Obekt([string]$tyalo) {
    if (-not $tyalo) { return $null }
    try { return ($tyalo | ConvertFrom-Json) } catch { return $null }
}

function Tekst([string]$otnositelen) {
    $pat = Join-Path $hranilishte $otnositelen
    if (-not (Test-Path $pat)) { return '' }
    return [IO.File]::ReadAllText($pat, [Text.Encoding]::UTF8)
}

# Zasada 1 ot drugata i strana (Etap 8): masiv s EDIN element se razgazhda do
# samiya obekt, znachi `-is [array]` e lazha za nego. Privezhdaneto kam
# [object[]] varshi rabota i za edinichen obekt, i za masiv.
function Spisak([string]$pat, [string]$token) {
    $o = Zayavka ($api + $pat) 'GET' $null $token

    if ($o.Kod -ne 200) { return @() }

    $razbrano = Obekt $o.Telo

    if ($null -eq $razbrano) { return @() }
    if ($razbrano.PSObject.Properties['items']) { return [object[]]$razbrano.items }

    return [object[]]$razbrano
}

Write-Host ''
Write-Host 'Etap 9 - klientski profil: registraciya, adresi, granica' -ForegroundColor Cyan
Write-Host ''

$parola = $Parola

if (-not $parola) {
    $taen = Read-Host 'Parola na testovite profili' -AsSecureString
    $ukazatel = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($taen)
    $parola = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($ukazatel)
    [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($ukazatel)
}

if ([string]::IsNullOrWhiteSpace($parola)) {
    Write-Host 'Bez parola proverkite za granicata nyamat smisal.' -ForegroundColor Red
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

$PREFIKS = 'p09'
$KLIENTSKA_PAROLA = 'Klient-Parola-9!'

# --- Imena na kirilica --------------------------------------------------

$IME = Duma @(0x0418, 0x0432, 0x0430, 0x043D)
$FAMILIYA = Duma @(0x0418, 0x0432, 0x0430, 0x043D, 0x043E, 0x0432)
$ETIKET = Duma @(0x0412, 0x043A, 0x044A, 0x0449, 0x0438)
$GRAD = Duma @(0x0421, 0x043E, 0x0444, 0x0438, 0x044F)
$DARZHAVA = Duma @(0x0411, 0x044A, 0x043B, 0x0433, 0x0430, 0x0440, 0x0438, 0x044F)
$ULICA = Duma @(0x0423, 0x043B, 0x0438, 0x0446, 0x0430, 0x0020, 0x0031)
$IME_NA_FIRMATA = Duma @(0x041F, 0x0435, 0x0440, 0x043E, 0x0020, 0x0045, 0x004F, 0x004F, 0x0044)
$ROLYA_KLIENT = Duma @(0x041A, 0x043B, 0x0438, 0x0435, 0x043D, 0x0442)
$ROLYA_UPRAVITEL = Duma @(0x0423, 0x043F, 0x0440, 0x0430, 0x0432, 0x0438, 0x0442, 0x0435, 0x043B)

# --- Pochistvane --------------------------------------------------------
# Klientite se triyat prez bazata: nyama krayna tochka za iztrivane na klient
# i tova e narochno (vzh. glavata). `sqlcmd -I` e zadalzhitelno - bez nego
# DELETE pada s "QUOTED_IDENTIFIER", zashtoto bazata ima filtriran indeks.

function Pochisti {
    $zayavka = @(
        "DELETE FROM CustomerAddresses WHERE UserId IN (SELECT Id FROM Users WHERE Email LIKE '$PREFIKS-%');",
        "DELETE FROM UserRoles WHERE UserId IN (SELECT Id FROM Users WHERE Email LIKE '$PREFIKS-%');",
        "DELETE FROM RefreshTokens WHERE UserId IN (SELECT Id FROM Users WHERE Email LIKE '$PREFIKS-%');",
        "DELETE FROM AuditLogs WHERE UserEmail LIKE '$PREFIKS-%';",
        "DELETE FROM EmailOutbox WHERE [To] LIKE '$PREFIKS-%';",
        "DELETE FROM Users WHERE Email LIKE '$PREFIKS-%';"
    ) -join ' '

    & sqlcmd -S localhost -d PeroDb -E -I -Q $zayavka | Out-Null
}

function BroyOstanali {
    $red = & sqlcmd -S localhost -d PeroDb -E -I -h -1 -W `
        -Q "SET NOCOUNT ON; SELECT COUNT(*) FROM Users WHERE Email LIKE '$PREFIKS-%';"

    $chislo = 0
    [void][int]::TryParse(($red | Where-Object { $_ -match '^\d+$' } | Select-Object -First 1), [ref]$chislo)

    return $chislo
}

Write-Host 'Pochistvane sled predishen pusk...' -ForegroundColor DarkGray
Pochisti

# --- Registraciyata -----------------------------------------------------

function NovImeyl([string]$belezhka) {
    return $PREFIKS + '-' + $belezhka + '-' + [Guid]::NewGuid().ToString('N').Substring(0, 8) + '@pero.bg'
}

function RegistriraySe([string]$imeyl, [string]$tayna = $KLIENTSKA_PAROLA) {
    return Zayavka ($api + '/api/auth/register') 'POST' (Json @{
        email     = $imeyl
        password  = $tayna
        firstName = $IME
        lastName  = $FAMILIYA
    })
}

$imeylNaKlienta = NovImeyl 'klient'
$registraciya = RegistriraySe $imeylNaKlienta
$klient = Obekt $registraciya.Telo

Otchet '1. Registraciyata sazdava profil i varshta token' `
    ($registraciya.Kod -eq 200 -and $klient -and $klient.accessToken) `
    ('kod: ' + $registraciya.Kod + ' ' + (Kod $registraciya.Telo))

if (-not $klient) {
    Write-Host 'Bez registraciya ostalnite proverki nyamat smisal.' -ForegroundColor Red
    Get-Process -Name Pero.Api -ErrorAction SilentlyContinue | Stop-Process -Force
    exit 1
}

$klientskiToken = [string]$klient.accessToken

Otchet '2. Kriteriy 1: profilat poluchava rolya Klient' `
    (@($klient.user.roles) -contains $ROLYA_KLIENT) `
    ('roli: ' + (@($klient.user.roles) -join ', '))

# Kriteriy 5 i R85: klientat VLIZA vednaga, bez potvarden imeyl.
$profilat = Obekt (Zayavka ($api + '/api/account/profile') 'GET' $null $klientskiToken).Telo

Otchet '3. Kriteriy 5: klientat vliza vednaga, bez potvarden imeyl' `
    ($profilat -and $profilat.emailConfirmed -eq $false -and $profilat.email -eq $imeylNaKlienta) `
    ('potvarden: ' + $(if ($profilat) { $profilat.emailConfirmed } else { 'nyama profil' }))

# Kriteriy 2: zaetiyat imeyl NE se kazva.
$vtoraRegistraciya = RegistriraySe $imeylNaKlienta

Otchet '4. Kriteriy 2: zaetiyat imeyl se otkazva BEZ da se kazva, che e zaet' `
    ($vtoraRegistraciya.Kod -eq 400 -and (Kod $vtoraRegistraciya.Telo) -eq 'auth.register_failed') `
    ('kod: ' + $vtoraRegistraciya.Kod + ' ' + (Kod $vtoraRegistraciya.Telo))

$slabaParola = RegistriraySe (NovImeyl 'slaba') 'kratka'

Otchet '5. Slabata parola poluchava istinskoto sabshtenie' `
    ($slabaParola.Kod -eq 400 -and (Kod $slabaParola.Telo) -ne 'auth.register_failed') `
    ('kod: ' + $slabaParola.Kod + ' ' + (Kod $slabaParola.Telo))

# Kriteriy 4: pragat za 'izprati pak'.
$predePak = Zayavka ($api + '/api/auth/resend-confirmation') 'POST' $null $klientskiToken

Otchet '6. Kriteriy 4: izprati pak predi praga se otkazva' `
    ($predePak.Kod -eq 400 -and (Kod $predePak.Telo) -eq 'auth.confirmation_too_soon') `
    ('kod: ' + $predePak.Kod + ' ' + (Kod $predePak.Telo))

$bezVhod = Zayavka ($api + '/api/auth/resend-confirmation') 'POST' $null $null

Otchet '7. Izprati pak bez vhod ne raboti' ($bezVhod.Kod -eq 401) ('kod: ' + $bezVhod.Kod)

# Kriteriy 3: izmislen token ne potvarzhdava.
$izmislen = Zayavka ($api + '/api/auth/confirm-email') 'POST' (Json @{
    email = $imeylNaKlienta
    token = 'nyama-takav-token'
})

Otchet '8. Kriteriy 3: izmislen token ne potvarzhdava imeyla' `
    ($izmislen.Kod -eq 400 -and (Kod $izmislen.Telo) -eq 'auth.invalid_confirmation') `
    ('kod: ' + $izmislen.Kod + ' ' + (Kod $izmislen.Telo))

$nepoznat = Zayavka ($api + '/api/auth/confirm-email') 'POST' (Json @{
    email = (NovImeyl 'nyama')
    token = 'nyama-takav-token'
})

Otchet '9. Nepoznatiyat imeyl dava SASHTIYA otkaz' `
    ($nepoznat.Kod -eq 400 -and (Kod $nepoznat.Telo) -eq 'auth.invalid_confirmation') `
    ('kod: ' + $nepoznat.Kod)

# Kriteriy 5, vtorata polovina: klientat vliza prez SASHTATA krayna tochka.
$vhodat = Token $imeylNaKlienta $KLIENTSKA_PAROLA

Otchet '10. Kriteriy 5: klientat vliza prez sashtata tochka kato sluzhitelite' `
    ([bool]$vhodat) ''

# --- Kriteriy 6: granicata ----------------------------------------------
# Nay-vazhnata grupa: klientskiyat token ne otvarya NITO EDNA admiska tochka.

$admiskiAdresi = @(
    '/api/users',
    '/api/audit',
    '/api/products',
    '/api/categories',
    '/api/media',
    '/api/seo/settings',
    '/api/redirects',
    '/api/attributes',
    '/api/brands',
    '/api/tags'
)

$probiti = New-Object System.Collections.Generic.List[string]

foreach ($adres in $admiskiAdresi) {
    $o = Zayavka ($api + $adres) 'GET' $null $klientskiToken

    if ($o.Kod -ne 401 -and $o.Kod -ne 403) {
        $probiti.Add($adres + ' -> ' + $o.Kod)
    }
}

Otchet '11. Kriteriy 6: klientskiyat token ne otvarya nito edna admiska tochka' `
    ($probiti.Count -eq 0) ('probiti: ' + ($probiti -join ', '))

$prava = Obekt (Zayavka ($api + '/api/auth/permissions') 'GET' $null $klientskiToken).Telo

Otchet '12. Klientat nyama nito edna politika' `
    ($prava -and @($prava.policies).Count -eq 0) `
    ('politiki: ' + $(if ($prava) { @($prava.policies).Count } else { 'nyama otgovor' }))

# Kriteriy 7: spisakat s potrebiteli ne pokazva klienti.
$namereni = @(Spisak ('/api/users?search=' + $PREFIKS + '&pageSize=50') $adminToken)

Otchet '13. Kriteriy 7: spisakat s potrebiteli ne pokazva klienti' `
    ($namereni.Count -eq 0) ('nameren: ' + $namereni.Count)

$sluzhiteli = @(Spisak '/api/users?pageSize=50' $adminToken)

Otchet '14. Spisakat prodalzhava da pokazva sluzhitelite' `
    ($sluzhiteli.Count -ge 1 -and @($sluzhiteli | Where-Object { $_.email -eq 'admin@pero.bg' }).Count -eq 1) `
    ('sluzhiteli: ' + $sluzhiteli.Count)

# Administratorat NE moje da pipne klienta po id.
$idNaKlienta = [string]$klient.user.id

$opitZaUpravitel = Zayavka ($api + '/api/users/' + $idNaKlienta) 'PUT' (Json @{
    firstName = $IME
    lastName  = $FAMILIYA
    role      = $ROLYA_UPRAVITEL
}) $adminToken

Otchet '15. Administratorat NE moje da napravi klienta upravitel' `
    ($opitZaUpravitel.Kod -eq 404) ('kod: ' + $opitZaUpravitel.Kod)

$chetene = Zayavka ($api + '/api/users/' + $idNaKlienta) 'GET' $null $adminToken

Otchet '16. Klientskiyat profil ne se chete ot admin ekrana' `
    ($chetene.Kod -eq 404) ('kod: ' + $chetene.Kod)

$izklyuchvane = Zayavka ($api + '/api/users/' + $idNaKlienta + '/deactivate') 'POST' $null $adminToken

Otchet '17. Klientat ne se izklyuchva ot admin ekrana' `
    ($izklyuchvane.Kod -eq 404) ('kod: ' + $izklyuchvane.Kod)

$otmyana = Zayavka ($api + '/api/users/' + $idNaKlienta + '/revoke-sessions') 'POST' $null $adminToken

Otchet '18. Sesiite na klienta ne se otmenyat ot admin ekrana' `
    ($otmyana.Kod -eq 404) ('kod: ' + $otmyana.Kod)

$pokana = Zayavka ($api + '/api/users/' + $idNaKlienta + '/resend-invite') 'POST' $null $adminToken

Otchet '19. Pokana do klient ne se prashta' ($pokana.Kod -eq 404) ('kod: ' + $pokana.Kod)

# --- Profilat i adresnata kniga -----------------------------------------

$redakciya = Zayavka ($api + '/api/account/profile') 'PUT' (Json @{
    firstName = $IME
    lastName  = $FAMILIYA
    phone     = '0888 123 456'
}) $klientskiToken

$sledRedakciya = Obekt $redakciya.Telo

Otchet '20. Profilat se redaktira' `
    ($redakciya.Kod -eq 200 -and $sledRedakciya.phone -eq '0888 123 456') `
    ('kod: ' + $redakciya.Kod)

$bezVhodProfil = Zayavka ($api + '/api/account/profile') 'GET' $null $null

Otchet '21. Profilat bez vhod ne se chete' ($bezVhodProfil.Kod -eq 401) `
    ('kod: ' + $bezVhodProfil.Kod)

# ZASADA 7 na PowerShell: imenata na promenlivi NE razlichavat regista.
# Parametarat `$firma` zasenchvashe globalnata `$FIRMA` (imeto na firmata) i
# `companyName` izlizashe `true` vmesto niz - a API-to otkazvashe s
# "The JSON value could not be converted to System.String". Greshkata
# socheshe kam JSON-a, prichinata beshe v imeto. Zatova globalnata se kazva
# `$IME_NA_FIRMATA`.
function AdresTyalo([string]$etiket, [bool]$firma = $false, [string]$eik = '204123456') {
    $telo = @{
        label                     = $etiket
        recipientName             = $IME + ' ' + $FAMILIYA
        phone                     = '0888 123 456'
        country                   = $DARZHAVA
        city                      = $GRAD
        postalCode                = '1000'
        line1                     = $ULICA
        line2                     = $null
        isCompany                 = $firma
        companyName               = $(if ($firma) { $IME_NA_FIRMATA } else { $null })
        companyRegistrationNumber = $eik
        companyVatNumber          = $null
        companyResponsiblePerson  = $(if ($firma) { $IME + ' ' + $FAMILIYA } else { $null })
    }

    return Json $telo
}

$parviyat = Zayavka ($api + '/api/account/addresses') 'POST' (AdresTyalo $ETIKET) $klientskiToken
$adresat = Obekt $parviyat.Telo

Otchet '22. Parviyat adres stava po podrazbirane i za dvete' `
    ($parviyat.Kod -eq 201 -and $adresat.isDefaultShipping -eq $true -and
        $adresat.isDefaultBilling -eq $true) `
    ('kod: ' + $parviyat.Kod + ' ' + (Kod $parviyat.Telo))

Otchet '23. Palniyat adres stava i za dostavka, i za fakturirane' `
    ($adresat -and $adresat.readyForShipping -eq $true -and $adresat.readyForBilling -eq $true) ''

$vtoriyat = Obekt (Zayavka ($api + '/api/account/addresses') 'POST' `
    (AdresTyalo ($ETIKET + ' 2')) $klientskiToken).Telo

Otchet '24. Vtoriyat adres NE stava po podrazbirane sam' `
    ($vtoriyat -and $vtoriyat.isDefaultShipping -eq $false) ''

# Kriteriy 10: zadavaneto SVALYA stariya po sashtata otmetka, a drugata
# otmetka ne se mesti.
$podrazbirane = Zayavka ($api + '/api/account/addresses/' + $vtoriyat.id + '/default') 'POST' `
    (Json @{ shipping = $true; billing = $false }) $klientskiToken

$sledPodrazbirane = @(Obekt $podrazbirane.Telo)

$zaDostavka = @($sledPodrazbirane | Where-Object { $_.isDefaultShipping })
$zaFakturirane = @($sledPodrazbirane | Where-Object { $_.isDefaultBilling })

Otchet '25. Kriteriy 10: tochno edin po podrazbirane za vsyaka otmetka' `
    ($podrazbirane.Kod -eq 200 -and $zaDostavka.Count -eq 1 -and $zaFakturirane.Count -eq 1) `
    ('dostavka: ' + $zaDostavka.Count + ' fakturirane: ' + $zaFakturirane.Count)

Otchet '26. Dvete otmetki sa otdelni: dostavkata se mesti, fakturiraneto ne' `
    ($zaDostavka.Count -eq 1 -and $zaDostavka[0].id -eq $vtoriyat.id -and
        $zaFakturirane.Count -eq 1 -and $zaFakturirane[0].id -eq $adresat.id) ''

$prazno = Zayavka ($api + '/api/account/addresses/' + $vtoriyat.id + '/default') 'POST' `
    (Json @{ shipping = $false; billing = $false }) $klientskiToken

Otchet '27. Podrazbirane bez nito edna otmetka se otkazva' `
    ($prazno.Kod -eq 400 -and (Kod $prazno.Telo) -eq 'account.nothing_to_set') `
    ('kod: ' + $prazno.Kod + ' ' + (Kod $prazno.Telo))

# Kriteriy 11: firma bez EIK stava za dostavka, ne za fakturirane.
$firmenOtgovor = Zayavka ($api + '/api/account/addresses') 'POST' `
    (AdresTyalo $IME_NA_FIRMATA $true '') $klientskiToken

$firmen = Obekt $firmenOtgovor.Telo

if ($firmenOtgovor.Kod -ne 201) {
    Write-Host ('       firmen adres -> ' + $firmenOtgovor.Kod + ' ' +
        $firmenOtgovor.Telo) -ForegroundColor DarkGray
}

Otchet '28. Kriteriy 11: firma bez EIK stava za dostavka, no ne za fakturirane' `
    ($firmen -and $firmen.readyForShipping -eq $true -and $firmen.readyForBilling -eq $false) `
    ('dostavka: ' + $(if ($firmen) { $firmen.readyForShipping } else { '' }) +
        ' fakturirane: ' + $(if ($firmen) { $firmen.readyForBilling } else { '' }))

Otchet '29. Lipsite za faktura se IZBROYAVAT, a ne se kazva prosto nevaliden' `
    ($firmen -and @($firmen.missingForBilling) -contains 'HasRegistrationNumber') `
    ('lipsi: ' + (@($firmen.missingForBilling) -join ', '))

# Firmenite poleta ostavat zapisani i sled svalyane na otmetkata.
$sledSvalyane = Obekt (Zayavka ($api + '/api/account/addresses/' + $firmen.id) 'PUT' `
    (AdresTyalo $IME_NA_FIRMATA $false '204123456') $klientskiToken).Telo

Otchet '30. Svalenata otmetka ne trie firmenite danni' `
    ($sledSvalyane -and $sledSvalyane.isCompany -eq $false -and
        $sledSvalyane.companyRegistrationNumber -eq '204123456' -and
        $sledSvalyane.readyForBilling -eq $true) ''

# --- Kriteriy 9: chuzhdite danni ----------------------------------------

$vtoriyatKlient = Obekt (RegistriraySe (NovImeyl 'chuzhd')).Telo
$chuzhdToken = [string]$vtoriyatKlient.accessToken

$chuzhdoChetene = Zayavka ($api + '/api/account/addresses/' + $adresat.id) 'PUT' `
    (AdresTyalo 'Prevzet') $chuzhdToken

$chuzhdoIztrivane = Zayavka ($api + '/api/account/addresses/' + $adresat.id) 'DELETE' `
    $null $chuzhdToken

$chuzhdoPodrazbirane = Zayavka ($api + '/api/account/addresses/' + $adresat.id + '/default') `
    'POST' (Json @{ shipping = $true; billing = $true }) $chuzhdToken

Otchet '31. Kriteriy 9: chuzhd adres varshta 404, NE 403' `
    ($chuzhdoChetene.Kod -eq 404 -and $chuzhdoIztrivane.Kod -eq 404 -and
        $chuzhdoPodrazbirane.Kod -eq 404) `
    ('redakciya: ' + $chuzhdoChetene.Kod + ' iztrivane: ' + $chuzhdoIztrivane.Kod +
        ' podrazbirane: ' + $chuzhdoPodrazbirane.Kod)

$negovite = @(Spisak '/api/account/addresses' $chuzhdToken)

Otchet '32. Klientat vizhda SAMO svoite adresi' ($negovite.Count -eq 0) `
    ('vizhda: ' + $negovite.Count)

$moite = @(Spisak '/api/account/addresses' $klientskiToken)

Otchet '33. A svoite gi vizhda vsichkite' ($moite.Count -eq 3) ('vizhda: ' + $moite.Count)

# --- Iztrivane i nasledyavane -------------------------------------------

$iztrivane = Zayavka ($api + '/api/account/addresses/' + $vtoriyat.id) 'DELETE' $null $klientskiToken

Otchet '34. Adresat se trie' ($iztrivane.Kod -eq 204) ('kod: ' + $iztrivane.Kod)

$sledIztrivane = @(Spisak '/api/account/addresses' $klientskiToken)
$novoPodrazbirane = @($sledIztrivane | Where-Object { $_.isDefaultShipping })

Otchet '35. Podrazbiraneto se nasledyava ot sledvashtiya' `
    ($sledIztrivane.Count -eq 2 -and $novoPodrazbirane.Count -eq 1) `
    ('adresi: ' + $sledIztrivane.Count + ' po podrazbirane: ' + $novoPodrazbirane.Count)

$izmislenAdres = Zayavka ($api + '/api/account/addresses/' + [Guid]::NewGuid()) 'DELETE' `
    $null $klientskiToken

Otchet '36. Izmislen adres varshta 404 s nareden kod' `
    ($izmislenAdres.Kod -eq 404 -and (Kod $izmislenAdres.Telo) -eq 'account.address_not_found') `
    ('kod: ' + $izmislenAdres.Kod + ' ' + (Kod $izmislenAdres.Telo))

$nepalen = Zayavka ($api + '/api/account/addresses') 'POST' (Json @{ label = 'Bez nishto' }) `
    $klientskiToken

Otchet '37. Nepalen adres ne se zapisva' ($nepalen.Kod -eq 400) ('kod: ' + $nepalen.Kod)

# --- Porachkite (R90) ----------------------------------------------------

$porachki = Zayavka ($api + '/api/account/orders') 'GET' $null $klientskiToken

Otchet '38. Porachkite sa prazen spisak do Etap 13' `
    ($porachki.Kod -eq 200 -and @(Obekt $porachki.Telo).Count -eq 0) `
    ('kod: ' + $porachki.Kod)

# Sluzhitelyat SASHTO ima profil: zonata e 'vlezliyat', ne 'klientat'.
$adminProfil = Zayavka ($api + '/api/account/profile') 'GET' $null $adminToken

Otchet '39. Sluzhitelyat sashto ima profil i adresna kniga' `
    ($adminProfil.Kod -eq 200) ('kod: ' + $adminProfil.Kod)

# --- Kriteriy 13: stranicite na profila nosyat noindex -------------------

$profilniAdresi = @(
    '/vhod',
    '/registraciya',
    '/zabravena-parola',
    '/nova-parola',
    '/potvardi-imeyl',
    '/profil',
    '/profil/adresi'
)

$bezNoindex = New-Object System.Collections.Generic.List[string]

foreach ($adres in $profilniAdresi) {
    $o = Zayavka ($api + $adres) 'GET' $null $null 'text/html'

    if ($o.Kod -ne 200) {
        $bezNoindex.Add($adres + ' -> ' + $o.Kod)
        continue
    }

    if (-not $o.Telo.Contains('noindex')) {
        $bezNoindex.Add($adres + ' -> bez noindex')
    }
}

Otchet '40. Kriteriy 13: vsichki profilni adresi davat 200 s noindex' `
    ($bezNoindex.Count -eq 0) ('problemni: ' + ($bezNoindex -join ', '))

# Sarvarnoto rendirane dava RAMKATA: zaglavie i H1 ima i bez JavaScript.
$vhodHtml = (Zayavka ($api + '/vhod') 'GET' $null $null 'text/html').Telo

Otchet '41. Stranicata za vhod nosi zaglavie i H1 i bez JavaScript' `
    ($vhodHtml.Contains('<h1>') -and $vhodHtml.Contains('<title>')) ''

# --- Proverki po fayl ----------------------------------------------------
# Pravilo ot Etap 7: koeto se pokazva NYAKADE, se proveryava po fayla, koyto
# go risuva. Tuk sa trite neshta, koito nikoy otgovor na API-to ne kazva.

$app = Tekst 'frontend\storefront\src\App.tsx'

Otchet '42. Vitrinata risuva profilnite adresi' `
    ($app.Contains('/profil') -and $app.Contains('PazenaZona') -and $app.Contains('/vhod')) ''

$pazena = Tekst 'frontend\storefront\src\auth\PazenaZona.tsx'

Otchet '43. Pazenata zona chaka sastoyanieto, a ne prenasochva vednaga' `
    ($pazena.Contains("'zarezhda'") -and $pazena.Contains('nakade')) ''

$header = Tekst 'frontend\storefront\src\components\header\Header.tsx'

Otchet '44. Hedarat vodi kam profila s vatreshna vrazka' `
    ($header.Contains('Vrazka') -and $header.Contains('/profil')) ''

# R89 e OTMENENO: router vav vitrinata NE vliza. Proverkata e tochno za tova
# razminavane - ako nyakoy go vkara po-kasno, tyabva da smeni i tazi proverka,
# i reda v plana.
$paket = Tekst 'frontend\storefront\package.json'

Otchet '45. Vitrinata e bez router (R73 ostava, R89 e otmeneno)' `
    (-not $paket.Contains('react-router')) ''

# --- Pochistvane sled sebe si --------------------------------------------

Write-Host ''
Write-Host 'Pochistvane sled puska...' -ForegroundColor DarkGray
Pochisti

Otchet '46. Skriptat se chisti sled sebe si' ((BroyOstanali) -eq 0) `
    ('ostanali profila: ' + (BroyOstanali))

# --- Dokumentaciyata -----------------------------------------------------

$dokumenti = @(
    [pscustomobject]@{ Pat = 'docs\api.md'; Dumi = @('/api/account') },
    [pscustomobject]@{ Pat = 'docs\dnevnik.md'; Dumi = @('9.8', 'AccountService') },
    [pscustomobject]@{ Pat = 'docs\plan.md'; Dumi = @('etap-09-profil') }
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

Otchet '47. Dokumentaciyata e dopalnena za Etap 9' ($lipsvashti.Count -eq 0) `
    ($lipsvashti -join '; ')

$az = Tekst 'tools\proverka-etap-09.ps1'
$neLatinica = [regex]::Matches($az, '[^\u0000-\u007F]')

Otchet '48. Skriptat e chista latinica (kirilicata se sglobyava ot kodove)' `
    ($neLatinica.Count -eq 0) ('ne-ASCII simvoli: ' + $neLatinica.Count)

# --- Kray ---------------------------------------------------------------

Get-Process -Name Pero.Api -ErrorAction SilentlyContinue | Stop-Process -Force

Write-Host ''
$cvyatNaReda = 'Green'
if ($script:uspeh -ne $script:obshto) { $cvyatNaReda = 'Red' }
Write-Host ('Rezultat: ' + $script:uspeh + ' ot ' + $script:obshto) -ForegroundColor $cvyatNaReda
Write-Host 'API-to e spryano zaradi bilda. Pusni .\tools\start.ps1, ako shte probvash v brauzara.' -ForegroundColor DarkGray
Write-Host ''

if ($script:uspeh -ne $script:obshto) { exit 1 }
