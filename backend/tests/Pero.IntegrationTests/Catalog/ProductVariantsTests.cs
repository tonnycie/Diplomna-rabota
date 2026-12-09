using System.Net;
using System.Net.Http.Json;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests.Catalog;

/// <summary>
/// Вариантите (Етап 5.4): матрицата, осите, артикулните номера, цените и
/// историята им.
///
/// Това е ядрото на Ф2.1 — „вариативни продукти, при които всеки вариант има
/// собствена цена, снимка и наличност“ — и цената на решение Р27 от Етап 4:
/// критерият се мери тук.
/// </summary>
[Collection(ApiCollection.Ime)]
public class ProductVariantsTests
{
    private readonly PeroApiFactory _fabrika;

    public ProductVariantsTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    [Fact]
    public async Task Matricata_ot_dve_osi_pravi_vsichki_sachetaniya()
    {
        var (klient, token) = await AdminAsync();
        var scena = await ScenaAsync(klient, token, "vr1", peroStoynosti: 3, cvyatStoynosti: 2);

        var rezultat = await GenerirayAsync(klient, token, scena, "VR1");

        // Три дебелини перо по два цвята: шест артикула, всеки със своя цена
        // и наличност. Точно това Ф2.1 иска и точно това конкурентът прави
        // като шест отделни продукта.
        Assert.Equal(6, rezultat.Created);
        Assert.Equal(0, rezultat.Skipped);
        Assert.Equal(6, rezultat.Variants.Length);

        Assert.All(rezultat.Variants, variant =>
        {
            Assert.Equal(2, variant.Axes.Length);
            Assert.Equal(749.00m, variant.Price);
            Assert.NotNull(variant.Sku);
        });

        // Всяко съчетание е различно: подписите не се повтарят.
        var podpisi = rezultat.Variants.Select(variant => variant.AxisKey).ToArray();

        Assert.Equal(6, podpisi.Distinct().Count());
    }

    [Fact]
    public async Task Vtoriyat_pusk_preskacha_sashtestvuvashtite()
    {
        var (klient, token) = await AdminAsync();
        var scena = await ScenaAsync(klient, token, "vr2", peroStoynosti: 2, cvyatStoynosti: 2);

        await GenerirayAsync(klient, token, scena, "VR2");

        var vtori = await GenerirayAsync(klient, token, scena, "VR2B");

        // Нищо ново, всичко прескочено. Отговорът го казва с число — инак
        // редакторът натиска бутона и не разбира защо таблицата е същата.
        Assert.Equal(0, vtori.Created);
        Assert.Equal(4, vtori.Skipped);
        Assert.Equal(4, vtori.Variants.Length);
    }

    [Fact]
    public async Task Matricata_mahva_prazniya_variant()
    {
        var (klient, token) = await AdminAsync();
        var scena = await ScenaAsync(klient, token, "vr3", peroStoynosti: 2, cvyatStoynosti: 1);

        var rezultat = await GenerirayAsync(klient, token, scena, "VR3");

        // Продуктът е бил без оси и е имал един „празен“ вариант (Р40).
        // Матрицата го замества: продукт с оси не може да има и общ вариант
        // без ос — той би се продавал като артикул без цвят и без перо.
        Assert.Equal(1, rezultat.RemovedEmpty);
        Assert.Equal(2, rezultat.Created);
        Assert.Equal(2, rezultat.Variants.Length);
        Assert.DoesNotContain(rezultat.Variants, variant => variant.AxisKey.Length == 0);
    }

    [Fact]
    public async Task Atribut_koyto_ne_e_os_se_otkazva()
    {
        var (klient, token) = await AdminAsync();
        var scena = await ScenaAsync(klient, token, "vr4", peroStoynosti: 2, cvyatStoynosti: 1);

        // „Материал“ е множествен избор, не ос: вариант по него би значел
        // артикул, който е и месинг, и лак — тоест два продукта, не два
        // варианта.
        var (atribut, stoynosti) = await SazdayAtributAsync(
            klient, token, "Материал vr4", "vr4-material", os: false, broyStoynosti: 2);

        var (kod, problem) = await OpitayMatricaAsync(klient, token, scena.Produkt, new[]
        {
            new { attributeId = atribut, valueIds = stoynosti },
        });

        Assert.Equal(HttpStatusCode.BadRequest, kod);
        Assert.Equal("product.axis_not_variant", problem?.Code);
    }

    [Fact]
    public async Task Stoynost_ot_drug_atribut_se_otkazva()
    {
        var (klient, token) = await AdminAsync();
        var scena = await ScenaAsync(klient, token, "vr5", peroStoynosti: 2, cvyatStoynosti: 2);

        var (kod, problem) = await OpitayMatricaAsync(klient, token, scena.Produkt, new[]
        {
            new { attributeId = scena.Pero, valueIds = scena.CvyatStoynosti },
        });

        Assert.Equal(HttpStatusCode.NotFound, kod);
        Assert.Equal("attribute_value.not_found", problem?.Code);
    }

    [Fact]
    public async Task Dva_varianta_s_edno_sachetanie_se_otkazvat()
    {
        var (klient, token) = await AdminAsync();
        var scena = await ScenaAsync(klient, token, "vr6", peroStoynosti: 2, cvyatStoynosti: 1);

        var parvi = await SazdayVariantAsync(klient, token, scena.Produkt, new
        {
            sku = "VR6-0001",
            price = 100m,
            stock = 1,
            isActive = true,
            axes = new[]
            {
                new { attributeId = scena.Pero, attributeValueId = scena.PeroStoynosti[0] },
            },
        });

        Assert.NotNull(parvi);

        var (kod, problem) = await OpitayVariantAsync(klient, token, scena.Produkt, new
        {
            sku = "VR6-0002",
            price = 110m,
            stock = 1,
            isActive = true,
            axes = new[]
            {
                new { attributeId = scena.Pero, attributeValueId = scena.PeroStoynosti[0] },
            },
        });

        // Едно съчетание — един артикул. Инак магазинът продава едно нещо под
        // две имена и с две наличности.
        Assert.Equal(HttpStatusCode.Conflict, kod);
        Assert.Equal("product.axis_combination_taken", problem?.Code);
    }

    [Fact]
    public async Task Tavanat_na_matricata_se_pazi()
    {
        var (klient, token) = await AdminAsync();
        var scena = await ScenaAsync(klient, token, "vr7", peroStoynosti: 8, cvyatStoynosti: 8);

        var (kod, problem) = await OpitayMatricaAsync(klient, token, scena.Produkt, new[]
        {
            new { attributeId = scena.Pero, valueIds = scena.PeroStoynosti },
            new { attributeId = scena.Cvyat, valueIds = scena.CvyatStoynosti },
        });

        // 64 реда наведнъж не се поддържат на ръка. По-добре отказ с число,
        // отколкото таблица, която редакторът чисти ред по ред.
        Assert.Equal(HttpStatusCode.BadRequest, kod);
        Assert.Equal("product.too_many_variants", problem?.Code);
    }

    [Fact]
    public async Task Posledniyat_variant_ne_se_trie()
    {
        var (klient, token) = await AdminAsync();
        var scena = await ScenaAsync(klient, token, "vr8", peroStoynosti: 2, cvyatStoynosti: 1);

        var varianti = await VariantiAsync(klient, token, scena.Produkt);

        Assert.Single(varianti);

        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Delete, $"/api/variants/{varianti[0].Id}", accessToken: token);

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
        Assert.Equal("product.variant_required", (await otgovor.ProblemAsync())?.Code);
    }

    [Fact]
    public async Task Promyanata_na_cenata_pishe_red_v_istoriyata()
    {
        var (klient, token) = await AdminAsync();
        var scena = await ScenaAsync(klient, token, "vr9", peroStoynosti: 2, cvyatStoynosti: 1);

        var variant = (await VariantiAsync(klient, token, scena.Produkt))[0];

        var sledSazdavane = await IstoriyaAsync(klient, token, variant.Id);

        // Създаването вече е сложило първия ред: историята трябва да започва
        // от деня, в който цената е станала цена.
        Assert.Single(sledSazdavane);

        await PromeniVariantAsync(klient, token, variant, cena: 699.00m);
        await PromeniVariantAsync(klient, token, variant, cena: 649.00m);

        var istoriya = await IstoriyaAsync(klient, token, variant.Id);

        Assert.Equal(3, istoriya.Length);
        Assert.Equal(649.00m, istoriya[0].Price);
        Assert.Equal(699.00m, istoriya[1].Price);
    }

    [Fact]
    public async Task Promyana_samo_na_nalichnostta_ne_pishe_v_istoriyata()
    {
        var (klient, token) = await AdminAsync();
        var scena = await ScenaAsync(klient, token, "vr10", peroStoynosti: 2, cvyatStoynosti: 1);

        var variant = (await VariantiAsync(klient, token, scena.Produkt))[0];

        await PromeniVariantAsync(klient, token, variant, cena: variant.Price, nalichnost: 42);

        var istoriya = await IstoriyaAsync(klient, token, variant.Id);

        // Инак всяко записване на наличност би сложило ред и правилото за 30
        // дни в Етап 8 би гледало в шум.
        Assert.Single(istoriya);
    }

    [Fact]
    public async Task Promocionalna_cena_nad_redovnata_se_otkazva()
    {
        var (klient, token) = await AdminAsync();
        var scena = await ScenaAsync(klient, token, "vr11", peroStoynosti: 2, cvyatStoynosti: 1);

        var variant = (await VariantiAsync(klient, token, scena.Produkt))[0];

        var kod = await OpitayPromyanaAsync(klient, token, variant.Id, new
        {
            sku = variant.Sku,
            price = 100m,
            salePrice = 120m,
            stock = variant.Stock,
            isActive = true,
        });

        // Зачертана цена над истинската е точно онова, което Омнибус
        // директивата забранява.
        Assert.Equal(HttpStatusCode.BadRequest, kod);
    }

    [Fact]
    public async Task Period_s_kray_predi_nachalo_se_otkazva()
    {
        var (klient, token) = await AdminAsync();
        var scena = await ScenaAsync(klient, token, "vr12", peroStoynosti: 2, cvyatStoynosti: 1);

        var variant = (await VariantiAsync(klient, token, scena.Produkt))[0];

        var kod = await OpitayPromyanaAsync(klient, token, variant.Id, new
        {
            sku = variant.Sku,
            price = 100m,
            salePrice = 80m,
            saleStartsAt = "2026-12-20T00:00:00+02:00",
            saleEndsAt = "2026-12-10T00:00:00+02:00",
            stock = variant.Stock,
            isActive = true,
        });

        Assert.Equal(HttpStatusCode.BadRequest, kod);
    }

    [Fact]
    public async Task Podredbata_iska_vsichki_varianti()
    {
        var (klient, token) = await AdminAsync();
        var scena = await ScenaAsync(klient, token, "vr13", peroStoynosti: 3, cvyatStoynosti: 1);

        var rezultat = await GenerirayAsync(klient, token, scena, "VR13");
        var idta = rezultat.Variants.Select(variant => variant.Id).ToArray();

        var chastichna = await OpitayPodredbaAsync(klient, token, scena.Produkt, idta[..2]);
        var cyala = await OpitayPodredbaAsync(
            klient, token, scena.Produkt, [idta[2], idta[0], idta[1]]);

        // Цялата подредба наведнъж, както при категориите: частичната оставя
        // два варианта с един номер.
        Assert.Equal(HttpStatusCode.BadRequest, chastichna);
        Assert.Equal(HttpStatusCode.NoContent, cyala);

        var sled = await VariantiAsync(klient, token, scena.Produkt);

        Assert.Equal(idta[2], sled[0].Id);
    }

    // --- Помощници ------------------------------------------------------

    private sealed record Scena(
        Guid Produkt,
        Guid Pero,
        Guid[] PeroStoynosti,
        Guid Cvyat,
        Guid[] CvyatStoynosti);

    private async Task<(HttpClient Klient, string Token)> AdminAsync()
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.AdminImeyl);

        return (klient, sesiya.AccessToken);
    }

    /// <summary>Продукт плюс две оси с речниците им — най-малката сцена за вариант.</summary>
    private static async Task<Scena> ScenaAsync(
        HttpClient klient,
        string token,
        string prefiks,
        int peroStoynosti,
        int cvyatStoynosti)
    {
        var kategoriya = await SazdayAsync<KategoriyaDetailTyalo>(
            klient, token, "/api/categories",
            new { name = $"Категория {prefiks}", slug = $"{prefiks}-kategoriya" });

        var marka = await SazdayAsync<MarkaDetailTyalo>(
            klient, token, "/api/brands",
            new { name = $"Марка {prefiks}", slug = $"{prefiks}-marka" });

        var produkt = await SazdayAsync<ProduktDetailTyalo>(
            klient, token, "/api/products",
            new
            {
                name = $"Продукт {prefiks}",
                slug = $"{prefiks}-produkt",
                kind = "Instrument",
                categoryId = kategoriya.Id,
                brandId = marka.Id,
                shortDescription = "Писалка със златно перо.",
                description = "<p>Описание за този магазин.</p>",
                manufacturerName = "Newell Brands",
                manufacturerAddress = "Atlanta, GA, USA",
                euResponsibleName = "Newell Europe",
                euResponsibleAddress = "Hoofddorp, Nederland",
                sku = $"{prefiks.ToUpperInvariant()}-BAZA",
                price = 749.00m,
                stock = 2,
            });

        var (pero, peroIdta) = await SazdayAtributAsync(
            klient, token, $"Дебелина {prefiks}", $"{prefiks}-pero",
            os: true, broyStoynosti: peroStoynosti);

        var (cvyat, cvyatIdta) = await SazdayAtributAsync(
            klient, token, $"Цвят {prefiks}", $"{prefiks}-cvyat",
            os: true, broyStoynosti: cvyatStoynosti);

        return new Scena(produkt.Id, pero, peroIdta, cvyat, cvyatIdta);
    }

    private static async Task<(Guid Atribut, Guid[] Stoynosti)> SazdayAtributAsync(
        HttpClient klient,
        string token,
        string ime,
        string slug,
        bool os,
        int broyStoynosti)
    {
        var atribut = await SazdayAsync<AtributDetailTyalo>(
            klient, token, "/api/attributes",
            new
            {
                name = ime,
                slug,
                inputKind = os ? "Select" : "MultiSelect",
                isVariantAxis = os,
                isFilterable = true,
                helpText = "Какво значи това свойство за купувача.",
            });

        var stoynosti = new List<Guid>();

        for (var nomer = 1; nomer <= broyStoynosti; nomer++)
        {
            var stoynost = await SazdayAsync<StoynostTyalo>(
                klient, token, $"/api/attributes/{atribut.Id}/values",
                new { name = $"{ime} {nomer}", slug = $"{slug}-{nomer}" });

            stoynosti.Add(stoynost.Id);
        }

        return (atribut.Id, stoynosti.ToArray());
    }

    private static async Task<T> SazdayAsync<T>(
        HttpClient klient,
        string token,
        string pat,
        object telo)
    {
        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(HttpMethod.Post, pat, telo, token);

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.Created, otgovor.StatusCode);

        return await otgovor.Content.ReadFromJsonAsync<T>()
            ?? throw new InvalidOperationException($"{pat} не върна тяло.");
    }

    private static async Task<MatricaTyalo> GenerirayAsync(
        HttpClient klient,
        string token,
        Scena scena,
        string osnovaNaNomer)
    {
        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post,
            $"/api/products/{scena.Produkt}/variants/generate",
            new
            {
                axes = new object[]
                {
                    new { attributeId = scena.Pero, valueIds = scena.PeroStoynosti },
                    new { attributeId = scena.Cvyat, valueIds = scena.CvyatStoynosti },
                },
                price = 749.00m,
                stock = 2,
                skuPrefix = osnovaNaNomer,
            },
            token);

        using var otgovor = await klient.SendAsync(zayavka);

        otgovor.EnsureSuccessStatusCode();

        return await otgovor.Content.ReadFromJsonAsync<MatricaTyalo>()
            ?? throw new InvalidOperationException("Матрицата не върна тяло.");
    }

    private static async Task<(HttpStatusCode Kod, ProblemTyalo? Problem)> OpitayMatricaAsync(
        HttpClient klient,
        string token,
        Guid produkt,
        object osi)
    {
        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post,
            $"/api/products/{produkt}/variants/generate",
            new { axes = osi, price = 100m, stock = 1 },
            token);

        using var otgovor = await klient.SendAsync(zayavka);

        return otgovor.IsSuccessStatusCode
            ? (otgovor.StatusCode, null)
            : (otgovor.StatusCode, await otgovor.ProblemAsync());
    }

    private static async Task<VariantTyalo?> SazdayVariantAsync(
        HttpClient klient,
        string token,
        Guid produkt,
        object telo)
    {
        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post, $"/api/products/{produkt}/variants", telo, token);

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.Created, otgovor.StatusCode);

        return await otgovor.Content.ReadFromJsonAsync<VariantTyalo>();
    }

    private static async Task<(HttpStatusCode Kod, ProblemTyalo? Problem)> OpitayVariantAsync(
        HttpClient klient,
        string token,
        Guid produkt,
        object telo)
    {
        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post, $"/api/products/{produkt}/variants", telo, token);

        using var otgovor = await klient.SendAsync(zayavka);

        return otgovor.IsSuccessStatusCode
            ? (otgovor.StatusCode, null)
            : (otgovor.StatusCode, await otgovor.ProblemAsync());
    }

    private static async Task<VariantTyalo[]> VariantiAsync(
        HttpClient klient,
        string token,
        Guid produkt)
    {
        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get, $"/api/products/{produkt}/variants", accessToken: token);

        using var otgovor = await klient.SendAsync(zayavka);

        otgovor.EnsureSuccessStatusCode();

        return await otgovor.Content.ReadFromJsonAsync<VariantTyalo[]>() ?? [];
    }

    private static async Task PromeniVariantAsync(
        HttpClient klient,
        string token,
        VariantTyalo variant,
        decimal cena,
        int? nalichnost = null)
    {
        var kod = await OpitayPromyanaAsync(klient, token, variant.Id, new
        {
            sku = variant.Sku,
            price = cena,
            stock = nalichnost ?? variant.Stock,
            isActive = true,
        });

        Assert.Equal(HttpStatusCode.OK, kod);
    }

    private static async Task<HttpStatusCode> OpitayPromyanaAsync(
        HttpClient klient,
        string token,
        Guid variant,
        object telo)
    {
        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Put, $"/api/variants/{variant}", telo, token);

        using var otgovor = await klient.SendAsync(zayavka);

        return otgovor.StatusCode;
    }

    private static async Task<IstoriyaTyalo[]> IstoriyaAsync(
        HttpClient klient,
        string token,
        Guid variant)
    {
        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get, $"/api/variants/{variant}/price-history", accessToken: token);

        using var otgovor = await klient.SendAsync(zayavka);

        otgovor.EnsureSuccessStatusCode();

        return await otgovor.Content.ReadFromJsonAsync<IstoriyaTyalo[]>() ?? [];
    }

    private static async Task<HttpStatusCode> OpitayPodredbaAsync(
        HttpClient klient,
        string token,
        Guid produkt,
        Guid[] idta)
    {
        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post,
            $"/api/products/{produkt}/variants/reorder",
            new { ids = idta },
            token);

        using var otgovor = await klient.SendAsync(zayavka);

        return otgovor.StatusCode;
    }
}
