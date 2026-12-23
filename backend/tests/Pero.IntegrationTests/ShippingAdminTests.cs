using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pero.Application.Checkout;
using Pero.Domain.Orders;
using Pero.Domain.Shipping;
using Pero.IntegrationTests.Infrastructure;
using Pero.Infrastructure.Persistence;

namespace Pero.IntegrationTests;

/// <summary>
/// Админ: методи на доставка, начини на плащане и търговските настройки
/// (Етап 11).
///
/// Предметът е трояк: кой има право (политика `Admin`, не `Catalog`), какво
/// отказва сървърът (зает код, нелепа ставка, час извън денонощието) и — най-
/// важното — че записаното оттук наистина стига до витрината. Екран, който
/// казва „записано“, а магазинът продължава със старото число, е по-лош от
/// липсващ екран.
/// </summary>
[Collection(ApiCollection.Ime)]
public class ShippingAdminTests
{
    private readonly PeroApiFactory _fabrika;

    public ShippingAdminTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    // --- Право на достъп ----------------------------------------------------

    [Fact]
    public async Task Bez_vhod_metodite_ne_se_chetat()
    {
        var klient = await _fabrika.KlientAsync();

        using var otgovor = await klient.GetAsync("/api/shipping/methods");

        Assert.Equal(HttpStatusCode.Unauthorized, otgovor.StatusCode);
    }

    /// <summary>
    /// Управителят пипа цени на продукти, но НЕ и цената на доставката: тя
    /// важи за всяка поръчка и една грешка в нея пипа целия магазин наведнъж.
    /// </summary>
    [Fact]
    public async Task Upravitelyat_ne_pipa_metodite_na_dostavka()
    {
        var klient = await KatoAsync(PeroApiFactory.UpravitelImeyl);

        using var otgovor = await klient.GetAsync("/api/shipping/methods");

        Assert.Equal(HttpStatusCode.Forbidden, otgovor.StatusCode);
    }

    [Fact]
    public async Task Administratorat_chete_i_dvata_spisaka()
    {
        var klient = await KatoAsync(PeroApiFactory.AdminImeyl);

        var dostavka = await ChetiAsync<ShippingMethodView[]>(klient, "/api/shipping/methods");
        var plashtane = await ChetiAsync<PaymentMethodView[]>(klient, "/api/payment/methods");

        Assert.NotEmpty(dostavka);
        Assert.NotEmpty(plashtane);

        // Административният списък показва и ИЗКЛЮЧЕНИТЕ методи — иначе
        // изключен метод не може да бъде върнат обратно.
        Assert.All(dostavka, metod => Assert.False(string.IsNullOrWhiteSpace(metod.Code)));
    }

    // --- Живот на един метод ------------------------------------------------

    [Fact]
    public async Task Metodat_se_sazdava_promenya_i_trie()
    {
        var klient = await KatoAsync(PeroApiFactory.AdminImeyl);
        var kod = $"proba-{Guid.NewGuid():N}"[..18];

        var sazdaden = await SazdayMetodAsync(klient, kod);

        try
        {
            Assert.Equal(kod, sazdaden.Code);
            Assert.Equal(3.40m, sazdaden.Price);

            using var promyana = await klient.PutAsJsonAsync(
                $"/api/shipping/methods/{sazdaden.Id}",
                Vhod(kod) with { Name = "Пробен, преименуван", Price = 4.90m, LeadTimeDaysMax = 5 });

            Assert.Equal(HttpStatusCode.OK, promyana.StatusCode);

            var sled = (await promyana.Content.ReadFromJsonAsync<ShippingMethodView>())!;

            Assert.Equal("Пробен, преименуван", sled.Name);
            Assert.Equal(4.90m, sled.Price);
            Assert.Equal(5, sled.LeadTimeDaysMax);
        }
        finally
        {
            using var iztrit = await klient.DeleteAsync($"/api/shipping/methods/{sazdaden.Id}");

            Assert.Equal(HttpStatusCode.NoContent, iztrit.StatusCode);
        }

        using var ponovo = await klient.DeleteAsync($"/api/shipping/methods/{sazdaden.Id}");

        Assert.Equal(HttpStatusCode.NotFound, ponovo.StatusCode);
    }

    /// <summary>
    /// Зает код е КОНФЛИКТ, не лоша заявка: заявката е валидна, състоянието на
    /// базата я отказва. Същото правило като при таксономията от Етап 3.
    /// </summary>
    [Fact]
    public async Task Zaet_kod_dava_409()
    {
        var klient = await KatoAsync(PeroApiFactory.AdminImeyl);

        var sashtestvuvasht = (await ChetiAsync<ShippingMethodView[]>(
            klient,
            "/api/shipping/methods"))[0];

        using var otgovor = await klient.PostAsJsonAsync(
            "/api/shipping/methods",
            Vhod(sashtestvuvasht.Code));

        Assert.Equal(HttpStatusCode.Conflict, otgovor.StatusCode);
        Assert.Contains("code_taken", await otgovor.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    /// <summary>
    /// Кодът се сваля в малки букви. Иначе „OFFICE“ и „office“ биха били два
    /// метода, а съвместимостта с плащането ги различава ТОЧНО по кода.
    /// </summary>
    [Fact]
    public async Task Kodat_se_zapisva_s_malki_bukvi()
    {
        var klient = await KatoAsync(PeroApiFactory.AdminImeyl);
        var kod = $"PROBA-{Guid.NewGuid():N}"[..18];

        var sazdaden = await SazdayMetodAsync(klient, kod);

        try
        {
            Assert.Equal(kod.ToLowerInvariant(), sazdaden.Code);
        }
        finally
        {
            using var _ = await klient.DeleteAsync($"/api/shipping/methods/{sazdaden.Id}");
        }
    }

    /// <summary>
    /// Разменени срокове не раждат прозорец наопаки („получаваш между 5 и 3
    /// ноември“): сървърът вдига максимума до минимума.
    /// </summary>
    [Fact]
    public async Task Razmeneni_srokove_se_opravyat_a_ne_se_zapisvat()
    {
        var klient = await KatoAsync(PeroApiFactory.AdminImeyl);
        var kod = $"proba-{Guid.NewGuid():N}"[..18];

        using var otgovor = await klient.PostAsJsonAsync(
            "/api/shipping/methods",
            Vhod(kod) with { LeadTimeDaysMin = 5, LeadTimeDaysMax = 2 });

        otgovor.EnsureSuccessStatusCode();

        var sazdaden = (await otgovor.Content.ReadFromJsonAsync<ShippingMethodView>())!;

        try
        {
            Assert.Equal(5, sazdaden.LeadTimeDaysMin);
            Assert.Equal(5, sazdaden.LeadTimeDaysMax);
        }
        finally
        {
            using var _ = await klient.DeleteAsync($"/api/shipping/methods/{sazdaden.Id}");
        }
    }

    /// <summary>
    /// Изключеният метод изчезва от витрината, но остава в админ списъка.
    /// Това е разликата между „скрит“ и „изтрит“ — и тя трябва да се види.
    /// </summary>
    [Fact]
    public async Task Izklyuchen_metod_ne_stiga_do_vitrinata()
    {
        var klient = await KatoAsync(PeroApiFactory.AdminImeyl);
        var gost = await _fabrika.KlientAsync();
        var kod = $"proba-{Guid.NewGuid():N}"[..18];

        var sazdaden = await SazdayMetodAsync(klient, kod);

        try
        {
            var vidim = await ChetiAsync<OpciiKratko>(gost, "/api/checkout/options");

            Assert.Contains(vidim.Shipping, metod => metod.Code == sazdaden.Code);

            using var izklyuchen = await klient.PutAsJsonAsync(
                $"/api/shipping/methods/{sazdaden.Id}",
                Vhod(kod) with { IsActive = false });

            izklyuchen.EnsureSuccessStatusCode();

            var skrit = await ChetiAsync<OpciiKratko>(gost, "/api/checkout/options");

            Assert.DoesNotContain(skrit.Shipping, metod => metod.Code == sazdaden.Code);

            var vAdmin = await ChetiAsync<ShippingMethodView[]>(klient, "/api/shipping/methods");

            Assert.Contains(vAdmin, metod => metod.Id == sazdaden.Id && !metod.IsActive);
        }
        finally
        {
            using var _ = await klient.DeleteAsync($"/api/shipping/methods/{sazdaden.Id}");
        }
    }

    /// <summary>
    /// Свой праг нула значи „винаги безплатна“, а null — „ползвай общия“. Две
    /// различни неща, и точно тук се проверява, че сървърът ги различава.
    ///
    /// Безплатна е, но пълната цена ОСТАВА: търговецът е сложил цена и после е
    /// казал „безплатна от нула нагоре“, тоест зачертаното число е смислено и
    /// показва спестеното. „Безплатна без зачертано“ е другият случай — цена
    /// нула — и той се проверява отделно по-долу.
    /// </summary>
    [Fact]
    public async Task Svoy_prag_nula_pravi_metoda_vinagi_bezplaten()
    {
        var klient = await KatoAsync(PeroApiFactory.AdminImeyl);
        var gost = await _fabrika.KlientAsync();
        var kod = $"proba-{Guid.NewGuid():N}"[..18];

        using var otgovor = await klient.PostAsJsonAsync(
            "/api/shipping/methods",
            Vhod(kod) with { FreeOver = 0m });

        otgovor.EnsureSuccessStatusCode();

        var sazdaden = (await otgovor.Content.ReadFromJsonAsync<ShippingMethodView>())!;

        try
        {
            Assert.Equal(0m, sazdaden.FreeOver);

            // Празна количка, сума нула — и методът пак е безплатен.
            var opcii = await ChetiAsync<OpciiKratko>(gost, "/api/checkout/options");
            var vitrina = opcii.Shipping.Single(metod => metod.Code == kod);

            Assert.True(vitrina.Free);
            Assert.True(
                vitrina.FreeBecauseOfThreshold,
                "Платен метод със свой праг нула трябва да покаже зачертана цена.");
            Assert.Equal(3.40m, vitrina.FullPrice);
        }
        finally
        {
            using var _ = await klient.DeleteAsync($"/api/shipping/methods/{sazdaden.Id}");
        }
    }

    /// <summary>
    /// Метод с цена нула е безплатен по рождение: няма какво да се зачертае и
    /// „Безплатна“ стои само̀. Другата половина на решението по-горе.
    /// </summary>
    [Fact]
    public async Task Metod_s_cena_nula_e_bezplaten_bez_zachertano()
    {
        var klient = await KatoAsync(PeroApiFactory.AdminImeyl);
        var gost = await _fabrika.KlientAsync();
        var kod = $"proba-{Guid.NewGuid():N}"[..18];

        using var otgovor = await klient.PostAsJsonAsync(
            "/api/shipping/methods",
            Vhod(kod) with { Price = 0m, FreeOver = null });

        otgovor.EnsureSuccessStatusCode();

        var sazdaden = (await otgovor.Content.ReadFromJsonAsync<ShippingMethodView>())!;

        try
        {
            var opcii = await ChetiAsync<OpciiKratko>(gost, "/api/checkout/options");
            var vitrina = opcii.Shipping.Single(metod => metod.Code == kod);

            Assert.True(vitrina.Free);
            Assert.False(vitrina.FreeBecauseOfThreshold);
            Assert.Equal(0m, vitrina.FullPrice);
        }
        finally
        {
            using var _ = await klient.DeleteAsync($"/api/shipping/methods/{sazdaden.Id}");
        }
    }

    // --- Начини на плащане ---------------------------------------------------

    [Fact]
    public async Task Nachinat_na_plashtane_se_sazdava_i_trie()
    {
        var klient = await KatoAsync(PeroApiFactory.AdminImeyl);
        var kod = $"proba-{Guid.NewGuid():N}"[..18];

        using var otgovor = await klient.PostAsJsonAsync(
            "/api/payment/methods",
            new PaymentMethodInput(kod, "Пробен начин", "описание", 0m, true, 9));

        Assert.Equal(HttpStatusCode.Created, otgovor.StatusCode);

        var sazdaden = (await otgovor.Content.ReadFromJsonAsync<PaymentMethodView>())!;

        try
        {
            Assert.Equal(kod, sazdaden.Code);
            Assert.Equal(0m, sazdaden.Surcharge);
        }
        finally
        {
            using var iztrit = await klient.DeleteAsync($"/api/payment/methods/{sazdaden.Id}");

            Assert.Equal(HttpStatusCode.NoContent, iztrit.StatusCode);
        }
    }

    // --- Търговските настройки ------------------------------------------------

    [Fact]
    public async Task Nastroykite_na_magazina_se_chetat_i_zapisvat()
    {
        var klient = await KatoAsync(PeroApiFactory.AdminImeyl);

        var predi = await ChetiAsync<NastroykiTyalo>(klient, "/api/shop/settings");

        try
        {
            using var zapis = await klient.PutAsJsonAsync(
                "/api/shop/settings",
                predi with
                {
                    VatRate = 0.09m,
                    CutOffHour = 14,
                    BankIban = "BG18 RZBB 9155 1234 5678 90",
                    BankBic = " RZBBBGSF ",
                });

            Assert.Equal(HttpStatusCode.OK, zapis.StatusCode);

            var sled = (await zapis.Content.ReadFromJsonAsync<NastroykiTyalo>())!;

            Assert.Equal(0.09m, sled.VatRate);
            Assert.Equal(14, sled.CutOffHour);

            // IBAN и BIC се записват СЛЕТИ: банковият софтуер ги иска така, а
            // интервалите са начинът, по който хората ги четат.
            Assert.Equal("BG18RZBB91551234567890", sled.BankIban);
            Assert.Equal("RZBBBGSF", sled.BankBic);
        }
        finally
        {
            using var _ = await klient.PutAsJsonAsync("/api/shop/settings", predi);
        }
    }

    /// <summary>
    /// Ставката се подава като `double`, не като `decimal`: `InlineData` не
    /// приема десетичен литерал и мълчаливото превръщане е по-крехко от
    /// явното.
    /// </summary>
    [Theory]
    [InlineData(1.20, 16, "invalid_vat_rate")]
    [InlineData(-0.10, 16, "invalid_vat_rate")]
    [InlineData(0.20, 24, "invalid_cutoff_hour")]
    [InlineData(0.20, -1, "invalid_cutoff_hour")]
    public async Task Nelepi_stoynosti_se_otkazvat(double stavka, int chas, string kod)
    {
        var dds = (decimal)stavka;

        var klient = await KatoAsync(PeroApiFactory.AdminImeyl);

        var predi = await ChetiAsync<NastroykiTyalo>(klient, "/api/shop/settings");

        using var otgovor = await klient.PutAsJsonAsync(
            "/api/shop/settings",
            predi with { VatRate = dds, CutOffHour = chas });

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
        Assert.Contains(kod, await otgovor.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    // --- Метод, по който вече има поръчки (дълг 32, затворен в Етап 13) ------

    /// <summary>
    /// Поръчката е документ: тя трябва да може да каже как е доставена. Затова
    /// метод, по който е минала поръчка, не се трие, а се ИЗКЛЮЧВА — и точно
    /// това казва съобщението.
    /// </summary>
    [Fact]
    public async Task Metod_s_porachki_ne_se_trie()
    {
        var klient = await KatoAsync(PeroApiFactory.AdminImeyl);
        var kod = $"polzvan-{Guid.NewGuid():N}"[..18];

        var sazdaden = await SazdayMetodAsync(klient, kod);

        // Поръчката се прави ТУК, а не се разчита на оставена от друг тест:
        // иначе редът на пускане решава дали проверката изобщо проверява нещо.
        var porachka = await PorachkaZaMetodAsync(dostavka: sazdaden.Id, plashtane: null);

        try
        {
            using var otgovor = await klient.DeleteAsync($"/api/shipping/methods/{sazdaden.Id}");

            Assert.Equal(HttpStatusCode.Conflict, otgovor.StatusCode);
            Assert.Contains(
                "shipping.method_in_use",
                await otgovor.Content.ReadAsStringAsync(),
                StringComparison.Ordinal);

            // Методът е още там: отказът не трие наполовина.
            var sled = await ChetiAsync<ShippingMethodView[]>(klient, "/api/shipping/methods");

            Assert.Contains(sled, metod => metod.Id == sazdaden.Id);
        }
        finally
        {
            await IztriyPorachkaAsync(porachka);

            using var iztrit = await klient.DeleteAsync($"/api/shipping/methods/{sazdaden.Id}");

            Assert.Equal(HttpStatusCode.NoContent, iztrit.StatusCode);
        }
    }

    [Fact]
    public async Task Nachin_na_plashtane_s_porachki_ne_se_trie()
    {
        var klient = await KatoAsync(PeroApiFactory.AdminImeyl);
        var kod = $"platezh-{Guid.NewGuid():N}"[..18];

        var sazdaden = await SazdayPlashtaneAsync(klient, kod);
        var porachka = await PorachkaZaMetodAsync(dostavka: null, plashtane: sazdaden.Id);

        try
        {
            using var otgovor = await klient.DeleteAsync($"/api/payment/methods/{sazdaden.Id}");

            Assert.Equal(HttpStatusCode.Conflict, otgovor.StatusCode);
            Assert.Contains(
                "payment.method_in_use",
                await otgovor.Content.ReadAsStringAsync(),
                StringComparison.Ordinal);
        }
        finally
        {
            await IztriyPorachkaAsync(porachka);

            using var iztrit = await klient.DeleteAsync($"/api/payment/methods/{sazdaden.Id}");

            Assert.Equal(HttpStatusCode.NoContent, iztrit.StatusCode);
        }
    }

    /// <summary>
    /// Обратната страна: метод БЕЗ поръчки се трие както преди. Иначе
    /// проверката щеше да е заключен склад, не правило.
    /// </summary>
    [Fact]
    public async Task Metod_bez_porachki_se_trie()
    {
        var klient = await KatoAsync(PeroApiFactory.AdminImeyl);
        var kod = $"svoboden-{Guid.NewGuid():N}"[..18];

        var sazdaden = await SazdayMetodAsync(klient, kod);

        using var iztrit = await klient.DeleteAsync($"/api/shipping/methods/{sazdaden.Id}");

        Assert.Equal(HttpStatusCode.NoContent, iztrit.StatusCode);
    }

    // --- Помощници ------------------------------------------------------------

    private async Task<HttpClient> KatoAsync(string imeyl)
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(imeyl);

        klient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", sesiya.AccessToken);

        return klient;
    }

    private static async Task<T> ChetiAsync<T>(HttpClient klient, string adres)
    {
        using var otgovor = await klient.GetAsync(adres);

        otgovor.EnsureSuccessStatusCode();

        return (await otgovor.Content.ReadFromJsonAsync<T>())!;
    }

    private static async Task<ShippingMethodView> SazdayMetodAsync(HttpClient klient, string kod)
    {
        using var otgovor = await klient.PostAsJsonAsync("/api/shipping/methods", Vhod(kod));

        Assert.Equal(HttpStatusCode.Created, otgovor.StatusCode);

        return (await otgovor.Content.ReadFromJsonAsync<ShippingMethodView>())!;
    }

    private static async Task<PaymentMethodView> SazdayPlashtaneAsync(HttpClient klient, string kod)
    {
        using var otgovor = await klient.PostAsJsonAsync(
            "/api/payment/methods",
            new PaymentMethodInput(
                Code: kod,
                Name: "Пробен начин",
                Description: "само за теста",
                Surcharge: 0m,
                IsActive: true,
                SortOrder: 99));

        Assert.Equal(HttpStatusCode.Created, otgovor.StatusCode);

        return (await otgovor.Content.ReadFromJsonAsync<PaymentMethodView>())!;
    }

    /// <summary>
    /// Поръчка, вързана за подадения метод, писана направо в базата.
    ///
    /// През HTTP не става: checkout-ът не предлага метод, създаден преди
    /// секунда с цена за тест, а и целта тук не е потокът на поръчката, а
    /// единственото ѝ свойство, което проверката гледа — връзката към метода.
    /// </summary>
    private Task<Guid> PorachkaZaMetodAsync(Guid? dostavka, Guid? plashtane) =>
        _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();

            var porachka = new Order
            {
                Id = Guid.CreateVersion7(),
                Number = $"PERO-0000-{Random.Shared.Next(100000, 999999)}",
                Email = $"metod-{Guid.NewGuid():N}@pero.test",
                AccessToken = Guid.NewGuid().ToString("N"),
                ShippingMethodId = dostavka,
                PaymentMethodId = plashtane,
            };

            baza.Orders.Add(porachka);

            await baza.SaveChangesAsync();

            return porachka.Id;
        });

    private Task IztriyPorachkaAsync(Guid id) =>
        _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();

            await baza.Orders.Where(red => red.Id == id).ExecuteDeleteAsync();
        });

    private static ShippingMethodInput Vhod(string kod) =>
        new(
            Code: kod,
            Name: "Пробен метод",
            Description: "само за теста",
            Carrier: null,
            Price: 3.40m,
            FreeOver: null,
            LeadTimeDaysMin: 1,
            LeadTimeDaysMax: 2,
            RequiresOffice: false,
            IsActive: true,
            SortOrder: 99);

    private sealed record NastroykiTyalo(
        decimal FreeShippingThreshold,
        decimal VatRate,
        int CutOffHour,
        string BankName,
        string BankIban,
        string BankBic,
        string BankHolder);

    private sealed record OpciiKratko(MetodKratko[] Shipping);

    private sealed record MetodKratko(
        string Code,
        bool Free,
        bool FreeBecauseOfThreshold,
        decimal FullPrice);
}
