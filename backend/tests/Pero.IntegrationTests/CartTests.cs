using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pero.Domain.Carts;
using Pero.Domain.Catalog;
using Pero.IntegrationTests.Infrastructure;
using Pero.Infrastructure.Persistence;

namespace Pero.IntegrationTests;

/// <summary>
/// Количката (Етап 10).
///
/// Предметът е двоен: самоличността (гост с бисквитка, влязъл с токен,
/// сливането между тях) и честността на числата (цена, прочетена наново,
/// наличност, недостъпен ред). Втората група е по-важната: количка, която
/// показва една сума и плаща друга, е най-скъпият дефект в магазин.
/// </summary>
[Collection(ApiCollection.Ime)]
public class CartTests
{
    private const string KlientskaParola = "Klientska-Parola-1";

    private readonly PeroApiFactory _fabrika;

    public CartTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    // --- Гост и бисквитка ---------------------------------------------------

    [Fact]
    public async Task Prazna_kolichka_se_chete_bez_vhod_i_bez_biskvitka()
    {
        var klient = await _fabrika.KlientAsync();

        using var otgovor = await klient.GetAsync("/api/cart");

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        var kolichka = (await otgovor.Content.ReadFromJsonAsync<KolichkaTyalo>())!;

        Assert.Empty(kolichka.Items);
        Assert.Equal(0, kolichka.ItemCount);
        Assert.Equal(0m, kolichka.Subtotal);
    }

    /// <summary>
    /// Четенето НЕ ражда запис: иначе всеки робот, минал през `/kolichka`,
    /// оставя ред в базата, а изоставените колички (Етап 19) стават нечетими
    /// от шум.
    /// </summary>
    [Fact]
    public async Task Chetene_bez_biskvitka_ne_sazdava_kolichka_v_bazata()
    {
        var predi = await BroyKolichkiAsync();

        var klient = await _fabrika.KlientSBiskvitkiAsync();
        using var otgovor = await klient.GetAsync("/api/cart");

        otgovor.EnsureSuccessStatusCode();

        Assert.Equal(predi, await BroyKolichkiAsync());
        Assert.DoesNotContain(
            CartLimits.ImeNaBiskvitka,
            string.Join(' ', otgovor.Headers.TryGetValues("Set-Cookie", out var redove)
                ? redove
                : []));
    }

    [Fact]
    public async Task Dobavyaneto_slaga_biskvitka_i_kolichkata_ozhivyava_pri_vtora_zayavka()
    {
        var scena = await ProduktScenata.Vzemi(_fabrika);
        var variant = await VariantAsync(scena.SkuCherenEF);
        var klient = await _fabrika.KlientSBiskvitkiAsync();

        var sled = await DobaviAsync(klient, variant, 2);

        Assert.Equal(2, sled.ItemCount);

        // Втора заявка, същият клиент: бисквитката носи ключа, количката е там.
        var ponovo = await ChetiAsync(klient);

        Assert.Single(ponovo.Items);
        Assert.Equal(2, ponovo.ItemCount);
    }

    [Fact]
    public async Task Drug_brauzar_ne_vizhda_chuzhdata_kolichka()
    {
        var scena = await ProduktScenata.Vzemi(_fabrika);
        var variant = await VariantAsync(scena.SkuCherenEF);

        var parviyat = await _fabrika.KlientSBiskvitkiAsync();
        await DobaviAsync(parviyat, variant, 1);

        var vtoriyat = await _fabrika.KlientSBiskvitkiAsync();
        var chuzhdata = await ChetiAsync(vtoriyat);

        Assert.Empty(chuzhdata.Items);
    }

    // --- Самоличността на реда (Р98) ----------------------------------------

    [Fact]
    public async Task Sashtiyat_variant_bez_gravirane_sabira_kolichestvata()
    {
        var scena = await ProduktScenata.Vzemi(_fabrika);
        var variant = await VariantAsync(scena.SkuCherenEF);
        var klient = await _fabrika.KlientSBiskvitkiAsync();

        await DobaviAsync(klient, variant, 1);
        var sled = await DobaviAsync(klient, variant, 2);

        Assert.Single(sled.Items);
        Assert.Equal(3, sled.Items[0].Quantity);
    }

    /// <summary>
    /// Критерий 4 и решение Р98: една и съща писалка с „За Мария“ и с „За
    /// Иван“ са два подаръка, не количество две. Сливането по вариант без
    /// оглед на текста би загубило единия надпис мълчаливо.
    /// </summary>
    [Fact]
    public async Task Dva_razlichni_teksta_za_gravirane_sa_dva_reda()
    {
        var scena = await ProduktScenata.Vzemi(_fabrika);
        var variant = await VariantAsync(scena.SkuCherenEF);
        var klient = await _fabrika.KlientSBiskvitkiAsync();

        await DobaviAsync(klient, variant, 1, "За Мария");
        var sled = await DobaviAsync(klient, variant, 1, "За Иван");

        Assert.Equal(2, sled.LineCount);
        Assert.Equal(2, sled.ItemCount);
        Assert.Contains(sled.Items, red => red.EngravingText == "За Мария");
        Assert.Contains(sled.Items, red => red.EngravingText == "За Иван");
    }

    [Fact]
    public async Task Sashtiyat_tekst_s_izlishni_intervali_e_sashtiyat_red()
    {
        var scena = await ProduktScenata.Vzemi(_fabrika);
        var variant = await VariantAsync(scena.SkuCherenEF);
        var klient = await _fabrika.KlientSBiskvitkiAsync();

        await DobaviAsync(klient, variant, 1, "За Мария");
        var sled = await DobaviAsync(klient, variant, 1, "  За Мария  ");

        Assert.Single(sled.Items);
        Assert.Equal(2, sled.Items[0].Quantity);
    }

    [Fact]
    public async Task Graviraneto_i_bez_gravirane_sa_dva_reda()
    {
        var scena = await ProduktScenata.Vzemi(_fabrika);
        var variant = await VariantAsync(scena.SkuCherenEF);
        var klient = await _fabrika.KlientSBiskvitkiAsync();

        await DobaviAsync(klient, variant, 1);
        var sled = await DobaviAsync(klient, variant, 1, "За Мария");

        Assert.Equal(2, sled.LineCount);
    }

    [Fact]
    public async Task Graviraneto_vliza_v_cenata_na_broyka()
    {
        var scena = await ProduktScenata.Vzemi(_fabrika);
        var variant = await VariantAsync(scena.SkuCherenEF);
        var klient = await _fabrika.KlientSBiskvitkiAsync();

        var bez = await DobaviAsync(klient, variant, 1);
        var cenaBez = bez.Items[0].UnitPrice;

        var sas = await DobaviAsync(klient, variant, 1, "За Мария");
        var redat = sas.Items.Single(red => red.EngravingText == "За Мария");

        Assert.NotNull(redat.EngravingPrice);
        Assert.Equal(cenaBez + redat.EngravingPrice, redat.UnitPrice);
    }

    [Fact]
    public async Task Tekst_za_gravirane_pri_produkt_bez_gravirane_se_otkazva()
    {
        // Аксесоарът, не патрончето: патрончето в сцената нарочно позволява
        // гравиране, за да се провери, че ТИПЪТ отрязва секцията на
        // продуктовата страница (Етап 8). Тук предметът е друг — продукт,
        // който наистина не се гравира.
        var scena = await ProduktScenata.Vzemi(_fabrika);
        var aksesoar = await ParviVariantAsync(scena.AksesoarSlug);
        var klient = await _fabrika.KlientSBiskvitkiAsync();

        using var otgovor = await klient.PostAsJsonAsync(
            "/api/cart/items",
            new { productVariantId = aksesoar, quantity = 1, engravingText = "За Мария" });

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
        Assert.Contains("cart.engraving_not_allowed", await otgovor.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Tekst_nad_limita_se_otkazva()
    {
        var scena = await ProduktScenata.Vzemi(_fabrika);
        var variant = await VariantAsync(scena.SkuCherenEF);
        var klient = await _fabrika.KlientSBiskvitkiAsync();

        using var otgovor = await klient.PostAsJsonAsync(
            "/api/cart/items",
            new
            {
                productVariantId = variant,
                quantity = 1,
                engravingText = new string('а', 300),
            });

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
        Assert.Contains("cart.engraving_too_long", await otgovor.Content.ReadAsStringAsync());
    }

    // --- Количество, наличност, лимити --------------------------------------

    [Fact]
    public async Task Kolichestvoto_se_smenya_i_sumata_se_preizchislyava()
    {
        var scena = await ProduktScenata.Vzemi(_fabrika);
        var variant = await VariantAsync(scena.SkuCherenEF);
        var klient = await _fabrika.KlientSBiskvitkiAsync();

        var sled = await DobaviAsync(klient, variant, 1);
        var edinichna = sled.Items[0].UnitPrice;

        using var otgovor = await klient.PutAsJsonAsync(
            $"/api/cart/items/{sled.Items[0].Id}",
            new { quantity = 3 });

        otgovor.EnsureSuccessStatusCode();

        var nova = (await otgovor.Content.ReadFromJsonAsync<KolichkaTyalo>())!;

        Assert.Equal(3, nova.ItemCount);
        Assert.Equal(edinichna * 3, nova.Subtotal);
    }

    [Fact]
    public async Task Nula_kato_kolichestvo_se_otkazva_a_ne_izprazva_reda()
    {
        var scena = await ProduktScenata.Vzemi(_fabrika);
        var variant = await VariantAsync(scena.SkuCherenEF);
        var klient = await _fabrika.KlientSBiskvitkiAsync();

        var sled = await DobaviAsync(klient, variant, 1);

        using var otgovor = await klient.PutAsJsonAsync(
            $"/api/cart/items/{sled.Items[0].Id}",
            new { quantity = 0 });

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
        Assert.Contains("cart.quantity_out_of_range", await otgovor.Content.ReadAsStringAsync());
        Assert.Single((await ChetiAsync(klient)).Items);
    }

    [Fact]
    public async Task Kolichestvo_nad_tavana_se_otkazva()
    {
        var scena = await ProduktScenata.Vzemi(_fabrika);
        var variant = await VariantAsync(scena.SkuCherenEF);
        var klient = await _fabrika.KlientSBiskvitkiAsync();

        using var otgovor = await klient.PostAsJsonAsync(
            "/api/cart/items",
            new
            {
                productVariantId = variant,
                quantity = CartLimits.MaksimumKolichestvoNaRed + 1,
            });

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
        Assert.Contains("cart.quantity_out_of_range", await otgovor.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Izcherpan_variant_ne_se_dobavya()
    {
        // Черен + M в сцената е изчерпан по рождение — нищо не се пипа, значи
        // нищо не остава сменено, ако тестът падне по средата.
        var scena = await ProduktScenata.Vzemi(_fabrika);
        var variant = await VariantAsync(scena.SkuCherenM);
        var klient = await _fabrika.KlientSBiskvitkiAsync();

        using var otgovor = await klient.PostAsJsonAsync(
            "/api/cart/items",
            new { productVariantId = variant, quantity = 1 });

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
        Assert.Contains("cart.out_of_stock", await otgovor.Content.ReadAsStringAsync());
    }

    /// <summary>
    /// Критерий 6, втората половина: наличността може да падне СЛЕД
    /// добавянето. Количката не поправя мълчаливо — предупреждава, защото
    /// мълчалива поправка кара човека да се чуди дали е сбъркал.
    /// </summary>
    [Fact]
    public async Task Spadnala_nalichnost_dava_preduprezhdenie_a_ne_malchi()
    {
        // Син + EF: наличност 3 в сцената, значи три броя се добавят законно.
        var scena = await ProduktScenata.Vzemi(_fabrika);
        var variant = await VariantAsync(scena.SkuSinEF);
        var klient = await _fabrika.KlientSBiskvitkiAsync();

        await DobaviAsync(klient, variant, 3);
        await SmeniNalichnostAsync(variant, 1);

        try
        {
            var kolichka = await ChetiAsync(klient);
            var redat = kolichka.Items.Single();

            Assert.Equal(3, redat.Quantity);
            Assert.Equal(1, redat.Stock);
            Assert.Equal("NedostatachnaNalichnost", redat.Warning);
        }
        finally
        {
            await SmeniNalichnostAsync(variant, 3);
        }
    }

    // --- Цената (Р96) --------------------------------------------------------

    /// <summary>
    /// Критерий 7: цената се чете НАНОВО при всяко показване, а промяната се
    /// съобщава. Замразена цена значи магазин, който продава на вчерашната
    /// цена; мълчалива промяна значи сума, различна от запомнената.
    /// </summary>
    [Fact]
    public async Task Promenena_cena_se_saobshtava_a_sumata_polzva_novata()
    {
        var scena = await ProduktScenata.Vzemi(_fabrika);
        var variant = await VariantAsync(scena.SkuCherenEF);
        var klient = await _fabrika.KlientSBiskvitkiAsync();

        var predi = await DobaviAsync(klient, variant, 1);
        var starata = predi.Items[0].UnitPrice;

        await SmeniCenaAsync(variant, starata + 20m);

        try
        {
            var sled = await ChetiAsync(klient);
            var redat = sled.Items.Single();

            Assert.Equal("PromenenaCena", redat.Warning);
            Assert.Equal(starata, redat.PriceAtAdd);
            Assert.Equal(starata + 20m, redat.UnitPrice);
            Assert.Equal(starata + 20m, sled.Subtotal);
        }
        finally
        {
            await SmeniCenaAsync(variant, starata);
        }
    }

    // --- Недостъпният ред (Р104) --------------------------------------------

    /// <summary>
    /// Критерий 8: скрит продукт оставя ВИДИМ, неактивен ред — човекът помни,
    /// че го е сложил, и мълчаливото изчезване го кара да търси какво още
    /// липсва. Редът обаче не участва в сумата: сума, която го включва,
    /// обещава покупка, която не може да стане.
    /// </summary>
    [Fact]
    public async Task Skrit_produkt_ostavya_neaktiven_red_izvan_sumata()
    {
        var scena = await ProduktScenata.Vzemi(_fabrika);
        var variant = await VariantAsync(scena.SkuCherenEF);
        var drug = await ParviVariantAsync(scena.AksesoarSlug);
        var klient = await _fabrika.KlientSBiskvitkiAsync();

        await DobaviAsync(klient, variant, 1);
        var sled = await DobaviAsync(klient, drug, 1);
        var cenataNaDrugiya = sled.Items.Single(red => red.ProductVariantId == drug).UnitPrice;

        await SmeniStatusAsync(scena.PisalkaId, ProductStatus.Hidden);

        try
        {
            var kolichka = await ChetiAsync(klient);
            var skritiyat = kolichka.Items.Single(red => red.ProductVariantId == variant);

            Assert.False(skritiyat.Available);
            Assert.Equal("Nedostapen", skritiyat.Warning);
            Assert.Equal(0m, skritiyat.LineTotal);
            Assert.True(kolichka.HasUnavailable);
            Assert.Equal(cenataNaDrugiya, kolichka.Subtotal);

            // Числото върху иконата брои всичко, което се вижда.
            Assert.Equal(2, kolichka.ItemCount);
        }
        finally
        {
            await SmeniStatusAsync(scena.PisalkaId, ProductStatus.Published);
        }
    }

    [Fact]
    public async Task Skrit_produkt_ne_se_dobavya_otnovo()
    {
        var scena = await ProduktScenata.Vzemi(_fabrika);
        var svalen = await ParviVariantAsync(scena.SvalenSlug);
        var klient = await _fabrika.KlientSBiskvitkiAsync();

        using var otgovor = await klient.PostAsJsonAsync(
            "/api/cart/items",
            new { productVariantId = svalen, quantity = 1 });

        Assert.Equal(HttpStatusCode.NotFound, otgovor.StatusCode);
        Assert.Contains("cart.variant_not_found", await otgovor.Content.ReadAsStringAsync());
    }

    // --- Премахване и изпразване --------------------------------------------

    [Fact]
    public async Task Redat_se_premahva()
    {
        var scena = await ProduktScenata.Vzemi(_fabrika);
        var variant = await VariantAsync(scena.SkuCherenEF);
        var klient = await _fabrika.KlientSBiskvitkiAsync();

        var sled = await DobaviAsync(klient, variant, 1);

        using var otgovor = await klient.DeleteAsync($"/api/cart/items/{sled.Items[0].Id}");

        otgovor.EnsureSuccessStatusCode();

        var prazna = (await otgovor.Content.ReadFromJsonAsync<KolichkaTyalo>())!;

        Assert.Empty(prazna.Items);
    }

    [Fact]
    public async Task Kolichkata_se_izprazva()
    {
        var scena = await ProduktScenata.Vzemi(_fabrika);
        var klient = await _fabrika.KlientSBiskvitkiAsync();

        await DobaviAsync(klient, await VariantAsync(scena.SkuCherenEF), 1);
        await DobaviAsync(klient, await ParviVariantAsync(scena.AksesoarSlug), 1);

        using var otgovor = await klient.DeleteAsync("/api/cart");

        otgovor.EnsureSuccessStatusCode();

        Assert.Empty((await ChetiAsync(klient)).Items);
    }

    /// <summary>
    /// Чужд ред връща 404, не 403 — същото правило като при адресите от
    /// Етап 9: 403 потвърждава, че редът съществува.
    /// </summary>
    [Fact]
    public async Task Chuzhd_red_vrashta_404()
    {
        var scena = await ProduktScenata.Vzemi(_fabrika);
        var variant = await VariantAsync(scena.SkuCherenEF);

        var sobstvenikat = await _fabrika.KlientSBiskvitkiAsync();
        var sled = await DobaviAsync(sobstvenikat, variant, 1);

        var chuzhdiyat = await _fabrika.KlientSBiskvitkiAsync();
        await DobaviAsync(chuzhdiyat, variant, 1);

        using var otgovor = await chuzhdiyat.DeleteAsync($"/api/cart/items/{sled.Items[0].Id}");

        Assert.Equal(HttpStatusCode.NotFound, otgovor.StatusCode);
        Assert.Single((await ChetiAsync(sobstvenikat)).Items);
    }

    // --- Сливането при вход (Р95) -------------------------------------------

    /// <summary>
    /// Критерий 3: вход слива количката на госта. Без това влизането изхвърля
    /// точно онова, което човекът току-що е избрал — а той влиза, за да го
    /// купи.
    /// </summary>
    [Fact]
    public async Task Vhodat_prenasya_kolichkata_na_gosta()
    {
        var scena = await ProduktScenata.Vzemi(_fabrika);
        var variant = await VariantAsync(scena.SkuCherenEF);
        var klient = await _fabrika.KlientSBiskvitkiAsync();
        var imeyl = await RegistriranAsync();

        await DobaviAsync(klient, variant, 2);
        await VlezAsync(klient, imeyl);

        var sled = await ChetiAsync(klient);

        Assert.Single(sled.Items);
        Assert.Equal(2, sled.ItemCount);
    }

    [Fact]
    public async Task Slivaneto_sabira_kolichestvata_po_variant_i_gravirane()
    {
        var scena = await ProduktScenata.Vzemi(_fabrika);
        var variant = await VariantAsync(scena.SkuCherenEF);
        var imeyl = await RegistriranAsync();

        // Профилна количка: влиза, слага един, излиза.
        var parviyat = await _fabrika.KlientSBiskvitkiAsync();
        await VlezAsync(parviyat, imeyl);
        await DobaviAsync(parviyat, variant, 1, "За Мария");

        // Същият човек, друг браузър: слага същото като гост, после влиза.
        var vtoriyat = await _fabrika.KlientSBiskvitkiAsync();
        await DobaviAsync(vtoriyat, variant, 2, "За Мария");
        await DobaviAsync(vtoriyat, variant, 1, "За Иван");
        await VlezAsync(vtoriyat, imeyl);

        var sled = await ChetiAsync(vtoriyat);

        Assert.Equal(2, sled.LineCount);
        Assert.Equal(3, sled.Items.Single(red => red.EngravingText == "За Мария").Quantity);
        Assert.Equal(1, sled.Items.Single(red => red.EngravingText == "За Иван").Quantity);
    }

    [Fact]
    public async Task Registraciyata_sashto_prenasya_kolichkata()
    {
        var scena = await ProduktScenata.Vzemi(_fabrika);
        var variant = await VariantAsync(scena.SkuCherenEF);
        var klient = await _fabrika.KlientSBiskvitkiAsync();

        await DobaviAsync(klient, variant, 1);

        using var registraciya = await klient.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                email = $"cart-{Guid.CreateVersion7():N}@pero.bg",
                password = KlientskaParola,
                firstName = "Иван",
                lastName = "Иванов",
                username = $"cart-{Guid.CreateVersion7():N}"[..30],
                acceptTerms = true,
                acceptPrivacy = true,
            });

        registraciya.EnsureSuccessStatusCode();

        var tyalo = (await registraciya.Content.ReadFromJsonAsync<VhodTyalo>())!;
        klient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", tyalo.AccessToken);

        Assert.Single((await ChetiAsync(klient)).Items);
    }

    [Fact]
    public async Task Gost_kolichkata_izchezva_sled_slivaneto()
    {
        var scena = await ProduktScenata.Vzemi(_fabrika);
        var variant = await VariantAsync(scena.SkuCherenEF);
        var klient = await _fabrika.KlientSBiskvitkiAsync();
        var imeyl = await RegistriranAsync();

        await DobaviAsync(klient, variant, 1);
        var predi = await BroyGostKolichkiAsync();

        await VlezAsync(klient, imeyl);

        Assert.Equal(predi - 1, await BroyGostKolichkiAsync());
    }

    // --- Прагът за безплатна доставка (Р101) --------------------------------

    [Fact]
    public async Task Pragat_se_chete_ot_nastroykite_i_lentata_ima_dve_sastoyaniya()
    {
        var scena = await ProduktScenata.Vzemi(_fabrika);
        var evtin = await ParviVariantAsync(scena.AksesoarSlug);
        var skap = await VariantAsync(scena.SkuCherenEF);
        var klient = await _fabrika.KlientSBiskvitkiAsync();

        var malko = await DobaviAsync(klient, evtin, 1);

        Assert.True(malko.FreeShipping.Show);

        if (malko.Subtotal < malko.FreeShipping.Threshold)
        {
            Assert.False(malko.FreeShipping.Reached);
            Assert.Equal(
                malko.FreeShipping.Threshold - malko.Subtotal,
                malko.FreeShipping.Remaining);
        }

        var mnogo = await DobaviAsync(klient, skap, 1);

        Assert.True(mnogo.FreeShipping.Reached);
        Assert.Equal(0m, mnogo.FreeShipping.Remaining);
        Assert.Equal(1m, mnogo.FreeShipping.Progress);
    }

    // --- Помощници ---------------------------------------------------------

    private static async Task<KolichkaTyalo> ChetiAsync(HttpClient klient)
    {
        using var otgovor = await klient.GetAsync("/api/cart");

        otgovor.EnsureSuccessStatusCode();

        return (await otgovor.Content.ReadFromJsonAsync<KolichkaTyalo>())!;
    }

    private static async Task<KolichkaTyalo> DobaviAsync(
        HttpClient klient,
        Guid variant,
        int kolichestvo,
        string? gravirane = null)
    {
        using var otgovor = await klient.PostAsJsonAsync(
            "/api/cart/items",
            new { productVariantId = variant, quantity = kolichestvo, engravingText = gravirane });

        otgovor.EnsureSuccessStatusCode();

        return (await otgovor.Content.ReadFromJsonAsync<KolichkaTyalo>())!;
    }

    private async Task<string> RegistriranAsync()
    {
        var imeyl = $"cart-{Guid.CreateVersion7():N}@pero.bg";
        var klient = await _fabrika.KlientAsync();

        using var registraciya = await klient.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                email = imeyl,
                password = KlientskaParola,
                firstName = "Иван",
                lastName = "Иванов",
                username = $"cart-{Guid.CreateVersion7():N}"[..30],
                acceptTerms = true,
                acceptPrivacy = true,
            });

        registraciya.EnsureSuccessStatusCode();

        return imeyl;
    }

    private static async Task VlezAsync(HttpClient klient, string imeyl)
    {
        klient.DefaultRequestHeaders.Authorization = null;

        using var vhod = await klient.PostAsJsonAsync(
            "/api/auth/login",
            new { email = imeyl, password = KlientskaParola });

        vhod.EnsureSuccessStatusCode();

        var tyalo = (await vhod.Content.ReadFromJsonAsync<VhodTyalo>())!;

        klient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", tyalo.AccessToken);
    }

    private Task<Guid> VariantAsync(string sku) =>
        _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();

            return await baza.ProductVariants
                .Where(variant => variant.Sku == sku)
                .Select(variant => variant.Id)
                .FirstAsync();
        });

    private Task<Guid> ParviVariantAsync(string slug) =>
        _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();

            return await baza.ProductVariants
                .Where(variant => variant.Product!.Slug == slug)
                .OrderBy(variant => variant.SortOrder)
                .ThenBy(variant => variant.Sku)
                .Select(variant => variant.Id)
                .FirstAsync();
        });

    private Task SmeniNalichnostAsync(Guid variant, int nalichnost) =>
        _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();

            await baza.ProductVariants
                .Where(red => red.Id == variant)
                .ExecuteUpdateAsync(red => red.SetProperty(x => x.Stock, nalichnost));
        });

    private Task SmeniCenaAsync(Guid variant, decimal cena) =>
        _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();

            await baza.ProductVariants
                .Where(red => red.Id == variant)
                .ExecuteUpdateAsync(red => red
                    .SetProperty(x => x.Price, cena)
                    .SetProperty(x => x.SalePrice, (decimal?)null));
        });

    private Task SmeniStatusAsync(Guid produkt, ProductStatus status) =>
        _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();

            await baza.Products
                .Where(red => red.Id == produkt)
                .ExecuteUpdateAsync(red => red.SetProperty(x => x.Status, status));
        });

    private Task<int> BroyKolichkiAsync() =>
        _fabrika.SObhvatAsync(dostavchik =>
            dostavchik.GetRequiredService<PeroDbContext>().Carts.CountAsync());

    private Task<int> BroyGostKolichkiAsync() =>
        _fabrika.SObhvatAsync(dostavchik =>
            dostavchik.GetRequiredService<PeroDbContext>()
                .Carts
                .CountAsync(kolichka => kolichka.UserId == null));

    private sealed record KolichkaTyalo(
        RedTyalo[] Items,
        int ItemCount,
        int LineCount,
        decimal Subtotal,
        decimal SubtotalLeva,
        bool HasUnavailable,
        int MaxEngravingExtraDays,
        LentaTyalo FreeShipping);

    private sealed record RedTyalo(
        Guid Id,
        Guid ProductId,
        Guid ProductVariantId,
        string ProductName,
        string ProductSlug,
        string? VariantSku,
        string? VariantLabel,
        Guid? ImageMediaAssetId,
        string? ImageAlt,
        int Quantity,
        decimal UnitPrice,
        decimal UnitPriceLeva,
        decimal LineTotal,
        decimal LineTotalLeva,
        decimal PriceAtAdd,
        string? EngravingText,
        decimal? EngravingPrice,
        int EngravingExtraDays,
        bool Available,
        int Stock,
        string Warning);

    private sealed record LentaTyalo(
        bool Show,
        bool Reached,
        decimal Threshold,
        decimal ThresholdLeva,
        decimal Remaining,
        decimal RemainingLeva,
        decimal Progress);
}
