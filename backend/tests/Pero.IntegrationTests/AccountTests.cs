using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Pero.Domain.Customers;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests;

/// <summary>
/// Профилът и адресната книга (Етап 9.3).
///
/// Най-важната група проверки тук е за ЧУЖДИТЕ данни: `AccountController` е
/// единствената зона, в която влезлият без служебна роля е законен
/// потребител, и всяка нейна крайна точка приема ид на запис от адреса.
/// Грешка в един от тези методи значи, че всеки клиент чете чужди адреси.
/// </summary>
[Collection(ApiCollection.Ime)]
public class AccountTests
{
    private const string KlientskaParola = "Klientska-Parola-1";

    private readonly PeroApiFactory _fabrika;

    public AccountTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    [Fact]
    public async Task Profilat_vrashta_sobstvenite_danni()
    {
        var (klient, imeyl) = await NovKlientAsync();

        var profil = await ChetiProfilAsync(klient);

        Assert.Equal(imeyl, profil.Email);
        Assert.Equal("Иван", profil.FirstName);
        Assert.False(profil.EmailConfirmed);
    }

    [Fact]
    public async Task Profilat_bez_vhod_ne_se_chete()
    {
        var klient = await _fabrika.KlientAsync();

        using var otgovor = await klient.GetAsync("/api/account/profile");

        Assert.Equal(HttpStatusCode.Unauthorized, otgovor.StatusCode);
    }

    [Fact]
    public async Task Profilat_se_redaktira()
    {
        var (klient, _) = await NovKlientAsync();

        using var otgovor = await klient.PutAsJsonAsync(
            "/api/account/profile",
            new { firstName = "Петър", lastName = "Петров", phone = "0888 123 456" });

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        var profil = await ChetiProfilAsync(klient);

        Assert.Equal("Петър", profil.FirstName);
        Assert.Equal("Петров", profil.LastName);
        Assert.Equal("0888 123 456", profil.Phone);
    }

    /// <summary>
    /// Празно поле се записва като `null`, не като празен низ: иначе
    /// „има ли телефон“ става две проверки вместо една, и втората рано или
    /// късно се забравя.
    /// </summary>
    [Fact]
    public async Task Praznoto_pole_se_zapisva_kato_nishto()
    {
        var (klient, _) = await NovKlientAsync();

        await klient.PutAsJsonAsync(
            "/api/account/profile", new { firstName = "   ", lastName = (string?)null, phone = "" });

        var profil = await ChetiProfilAsync(klient);

        Assert.Null(profil.FirstName);
        Assert.Null(profil.Phone);
    }

    // --- Адресната книга ---------------------------------------------------

    [Fact]
    public async Task Parviyat_adres_stava_po_podrazbirane_i_za_dvete()
    {
        var (klient, _) = await NovKlientAsync();

        var adresat = await DobaviAdresAsync(klient);

        Assert.True(adresat.IsDefaultShipping);
        Assert.True(adresat.IsDefaultBilling);
        Assert.True(adresat.ReadyForShipping);
        Assert.True(adresat.ReadyForBilling);
        Assert.Empty(adresat.MissingForBilling);
    }

    [Fact]
    public async Task Vtoriyat_adres_ne_stava_po_podrazbirane_sam()
    {
        var (klient, _) = await NovKlientAsync();

        await DobaviAdresAsync(klient, "Вкъщи");
        var vtori = await DobaviAdresAsync(klient, "Офис");

        Assert.False(vtori.IsDefaultShipping);
        Assert.False(vtori.IsDefaultBilling);
    }

    /// <summary>
    /// Критерий 10: точно един по подразбиране за доставка и точно един за
    /// фактуриране. Задаването на нов СВАЛЯ стария.
    /// </summary>
    [Fact]
    public async Task Zadavaneto_na_podrazbirane_svalya_stariya()
    {
        var (klient, _) = await NovKlientAsync();

        var parvi = await DobaviAdresAsync(klient, "Вкъщи");
        var vtori = await DobaviAdresAsync(klient, "Офис");

        using var otgovor = await klient.PostAsJsonAsync(
            $"/api/account/addresses/{vtori.Id}/default",
            new { shipping = true, billing = false });

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        var adresi = await ChetiAdresiAsync(klient);

        Assert.Single(adresi, adres => adres.IsDefaultShipping);
        Assert.Single(adresi, adres => adres.IsDefaultBilling);

        Assert.True(adresi.Single(adres => adres.Id == vtori.Id).IsDefaultShipping);

        // Фактурирането НЕ се е преместило: двете отметки са отделни (Р86).
        Assert.True(adresi.Single(adres => adres.Id == parvi.Id).IsDefaultBilling);
        Assert.False(adresi.Single(adres => adres.Id == parvi.Id).IsDefaultShipping);
    }

    [Fact]
    public async Task Podrazbirane_bez_nito_edna_otmetka_se_otkazva()
    {
        var (klient, _) = await NovKlientAsync();

        var adresat = await DobaviAdresAsync(klient);

        using var otgovor = await klient.PostAsJsonAsync(
            $"/api/account/addresses/{adresat.Id}/default",
            new { shipping = false, billing = false });

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
        Assert.Equal("account.nothing_to_set", await KodAsync(otgovor));
    }

    /// <summary>
    /// Критерий 11: фирма без ЕИК СТАВА за доставка и НЕ става за фактуриране.
    /// Двете пълноти са различни, и точно това разделение позволява на клиента
    /// да получи пратката, докато дописва фирмените си данни.
    /// </summary>
    [Fact]
    public async Task Firma_bez_eik_stava_za_dostavka_no_ne_za_fakturirane()
    {
        var (klient, _) = await NovKlientAsync();

        var adresat = await DobaviAdresAsync(klient, "Фирма", firma: true, eik: null);

        Assert.True(adresat.ReadyForShipping);
        Assert.False(adresat.ReadyForBilling);
        Assert.Contains(nameof(AddressFacts.HasRegistrationNumber), adresat.MissingForBilling);
    }

    /// <summary>
    /// Фирмените полета остават записани и след свалянето на отметката:
    /// клиент, който е сгрешил отметката, не бива да губи ЕИК-а си.
    /// </summary>
    [Fact]
    public async Task Svalenata_otmetka_ne_trie_firmenite_danni()
    {
        var (klient, _) = await NovKlientAsync();

        var adresat = await DobaviAdresAsync(klient, "Фирма", firma: true);

        using var redakciya = await klient.PutAsJsonAsync(
            $"/api/account/addresses/{adresat.Id}",
            Tyalo("Фирма", firma: false, eik: "204123456"));

        Assert.Equal(HttpStatusCode.OK, redakciya.StatusCode);

        var sled = await redakciya.Content.ReadFromJsonAsync<AdresTyalo>();

        Assert.NotNull(sled);
        Assert.False(sled!.IsCompany);
        Assert.Equal("204123456", sled.CompanyRegistrationNumber);

        // И понеже отметката е свалена, правилото вече не пита за тях.
        Assert.True(sled.ReadyForBilling);
    }

    [Fact]
    public async Task Adresat_se_redaktira()
    {
        var (klient, _) = await NovKlientAsync();

        var adresat = await DobaviAdresAsync(klient, "Вкъщи");

        using var otgovor = await klient.PutAsJsonAsync(
            $"/api/account/addresses/{adresat.Id}",
            Tyalo("При мама", grad: "Пловдив"));

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        var sled = await otgovor.Content.ReadFromJsonAsync<AdresTyalo>();

        Assert.Equal("При мама", sled!.Label);
        Assert.Equal("Пловдив", sled.City);

        // Подразбирането не се губи при редакция.
        Assert.True(sled.IsDefaultShipping);
    }

    [Fact]
    public async Task Adresat_se_trie_i_posledniyat_sashto()
    {
        var (klient, _) = await NovKlientAsync();

        var adresat = await DobaviAdresAsync(klient);

        using var otgovor = await klient.DeleteAsync($"/api/account/addresses/{adresat.Id}");

        Assert.Equal(HttpStatusCode.NoContent, otgovor.StatusCode);
        Assert.Empty(await ChetiAdresiAsync(klient));
    }

    /// <summary>
    /// Изтритият по подразбиране се наследява от следващия: иначе книгата
    /// остава с адреси и без избран, а плащането пита наново при всяка поръчка.
    /// </summary>
    [Fact]
    public async Task Podrazbiraneto_se_nasledyava_sled_iztrivane()
    {
        var (klient, _) = await NovKlientAsync();

        var parvi = await DobaviAdresAsync(klient, "Вкъщи");
        var vtori = await DobaviAdresAsync(klient, "Офис");

        using var iztrivane = await klient.DeleteAsync($"/api/account/addresses/{parvi.Id}");

        Assert.Equal(HttpStatusCode.NoContent, iztrivane.StatusCode);

        var adresi = await ChetiAdresiAsync(klient);

        Assert.Single(adresi);
        Assert.Equal(vtori.Id, adresi[0].Id);
        Assert.True(adresi[0].IsDefaultShipping);
        Assert.True(adresi[0].IsDefaultBilling);
    }

    // --- Чуждите данни -----------------------------------------------------

    /// <summary>
    /// Критерий 9 — най-важната проверка на подстъпката: чужд адрес връща
    /// **404**, не 403. Отделен 403 потвърждава, че такъв запис съществува, а
    /// това е точно информацията, която чужд човек няма право да получи.
    /// </summary>
    [Fact]
    public async Task Chuzhd_adres_vrashta_404_ne_403()
    {
        var (parviyat, _) = await NovKlientAsync();
        var (vtoriyat, _) = await NovKlientAsync();

        var chuzhd = await DobaviAdresAsync(parviyat, "Вкъщи");

        using var chetene = await vtoriyat.PutAsJsonAsync(
            $"/api/account/addresses/{chuzhd.Id}", Tyalo("Превзет"));

        using var iztrivane = await vtoriyat.DeleteAsync($"/api/account/addresses/{chuzhd.Id}");

        using var podrazbirane = await vtoriyat.PostAsJsonAsync(
            $"/api/account/addresses/{chuzhd.Id}/default", new { shipping = true, billing = true });

        Assert.Equal(HttpStatusCode.NotFound, chetene.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, iztrivane.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, podrazbirane.StatusCode);

        // И адресът е непокътнат: нито е преименуван, нито изтрит.
        var nepokatnat = await ChetiAdresiAsync(parviyat);

        Assert.Single(nepokatnat);
        Assert.Equal("Вкъщи", nepokatnat[0].Label);
    }

    [Fact]
    public async Task Klientat_vizhda_samo_svoite_adresi()
    {
        var (parviyat, _) = await NovKlientAsync();
        var (vtoriyat, _) = await NovKlientAsync();

        await DobaviAdresAsync(parviyat, "Вкъщи");
        await DobaviAdresAsync(parviyat, "Офис");
        await DobaviAdresAsync(vtoriyat, "Моят");

        var na_vtoriya = await ChetiAdresiAsync(vtoriyat);

        Assert.Single(na_vtoriya);
        Assert.Equal("Моят", na_vtoriya[0].Label);
    }

    [Fact]
    public async Task Izmislen_adres_vrashta_404()
    {
        var (klient, _) = await NovKlientAsync();

        using var otgovor = await klient.DeleteAsync(
            $"/api/account/addresses/{Guid.CreateVersion7()}");

        Assert.Equal(HttpStatusCode.NotFound, otgovor.StatusCode);
        Assert.Equal("account.address_not_found", await KodAsync(otgovor));
    }

    // --- Останалото --------------------------------------------------------

    [Fact]
    public async Task Nepalen_adres_ne_se_zapisva()
    {
        var (klient, _) = await NovKlientAsync();

        using var otgovor = await klient.PostAsJsonAsync(
            "/api/account/addresses", new { label = "Без нищо" });

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
    }

    /// <summary>
    /// Поръчките са Етап 13; крайната точка съществува от днес, за да не се
    /// сменя витрината утре (Р90).
    /// </summary>
    [Fact]
    public async Task Porachkite_sa_prazen_spisak_do_etap_13()
    {
        var (klient, _) = await NovKlientAsync();

        using var otgovor = await klient.GetAsync("/api/account/orders");

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);
        Assert.Empty(await otgovor.Content.ReadFromJsonAsync<object[]>() ?? []);
    }

    /// <summary>
    /// Служителят също има профил и адресна книга: зоната е „влезлият“, не
    /// „клиентът“. Иначе управител, който си поръча писалка, няма къде да
    /// запише адреса си.
    /// </summary>
    [Fact]
    public async Task Sluzhitelyat_sashto_ima_profil()
    {
        var klient = await _fabrika.KlientAsync();

        using var vhod = await klient.PostAsJsonAsync("/api/auth/login",
            new { email = PeroApiFactory.AdminImeyl, password = PeroApiFactory.Parola });

        var tyalo = await vhod.Content.ReadFromJsonAsync<VhodTyalo>();

        klient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", tyalo!.AccessToken);

        using var otgovor = await klient.GetAsync("/api/account/profile");

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);
    }

    // --- Помощници ---------------------------------------------------------

    private async Task<(HttpClient Klient, string Imeyl)> NovKlientAsync()
    {
        var imeyl = $"account-{Guid.CreateVersion7():N}@pero.bg";
        var klient = await _fabrika.KlientAsync();

        using var registraciya = await klient.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                email = imeyl,
                password = KlientskaParola,
                firstName = "Иван",
                lastName = "Иванов",
                username = $"account-{Guid.CreateVersion7():N}"[..30],
                acceptTerms = true,
                acceptPrivacy = true,
            });

        registraciya.EnsureSuccessStatusCode();

        var tyalo = await registraciya.Content.ReadFromJsonAsync<VhodTyalo>();

        klient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", tyalo!.AccessToken);

        return (klient, imeyl);
    }

    private static object Tyalo(
        string etiket,
        string grad = "София",
        bool firma = false,
        string? eik = "204123456")
    {
        return new
        {
            label = etiket,
            recipientName = "Иван Иванов",
            phone = "0888 123 456",
            country = "България",
            city = grad,
            postalCode = "1000",
            line1 = "ул. Отец Паисий 24",
            line2 = "ет. 3",
            isCompany = firma,
            companyName = firma ? "Перо ЕООД" : null,
            companyRegistrationNumber = eik,
            companyVatNumber = firma ? "BG204123456" : null,
            companyResponsiblePerson = firma ? "Иван Иванов" : null,
        };
    }

    private async Task<AdresTyalo> DobaviAdresAsync(
        HttpClient klient,
        string etiket = "Вкъщи",
        bool firma = false,
        string? eik = "204123456")
    {
        using var otgovor = await klient.PostAsJsonAsync(
            "/api/account/addresses", Tyalo(etiket, firma: firma, eik: eik));

        otgovor.EnsureSuccessStatusCode();

        return (await otgovor.Content.ReadFromJsonAsync<AdresTyalo>())!;
    }

    private static async Task<AdresTyalo[]> ChetiAdresiAsync(HttpClient klient)
    {
        using var otgovor = await klient.GetAsync("/api/account/addresses");

        otgovor.EnsureSuccessStatusCode();

        return (await otgovor.Content.ReadFromJsonAsync<AdresTyalo[]>())!;
    }

    private static async Task<ProfilTyalo> ChetiProfilAsync(HttpClient klient)
    {
        using var otgovor = await klient.GetAsync("/api/account/profile");

        otgovor.EnsureSuccessStatusCode();

        return (await otgovor.Content.ReadFromJsonAsync<ProfilTyalo>())!;
    }

    private static async Task<string?> KodAsync(HttpResponseMessage otgovor)
    {
        var problem = await otgovor.Content.ReadFromJsonAsync<ProblemTyalo>();

        return problem?.Code;
    }

    private sealed record ProblemTyalo(string? Code, string? Title);

    private sealed record VhodTyalo(string AccessToken);

    private sealed record ProfilTyalo(
        string Email,
        string? FirstName,
        string? LastName,
        string? Phone,
        bool EmailConfirmed,
        bool CanResendConfirmation);

    private sealed record AdresTyalo(
        Guid Id,
        string Label,
        string City,
        bool IsDefaultShipping,
        bool IsDefaultBilling,
        bool IsCompany,
        string? CompanyRegistrationNumber,
        bool ReadyForShipping,
        bool ReadyForBilling,
        string[] MissingForBilling);
}
