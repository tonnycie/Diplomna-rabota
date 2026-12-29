using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Pero.Infrastructure.Persistence;
using Pero.Infrastructure.Persistence.Seed;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests.Catalog;

/// <summary>
/// Наборите категории и марки на продукта (Р229): `null` значи „само
/// основната“, подаденият списък е пълният набор, основната е винаги сред
/// връзките, а синхронизацията маха само свалените. Всеки тест пише със свой
/// префикс `nb*`: адресите са уникални в целия магазин.
/// </summary>
[Collection(ApiCollection.Ime)]
public class ProductNaboriTests
{
    private readonly PeroApiFactory _fabrika;

    public ProductNaboriTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    // --- Създаване -----------------------------------------------------------

    [Fact]
    public async Task Sazdavane_bez_spisaci_pravi_nabora_ot_osnovnite()
    {
        var scena = await ScenaAsync("nb1");

        var produkt = await SazdayAsync(scena, "Писалка nb1", "nb1-pisalka");

        Assert.NotNull(produkt.CategoryIds);
        Assert.NotNull(produkt.BrandIds);
        Assert.Equal([scena.Kategoriya], produkt.CategoryIds);
        Assert.Equal([scena.Marka], produkt.BrandIds);

        var (kategorii, marki) = await VrazkiAsync(produkt.Id);

        Assert.Equal([scena.Kategoriya], kategorii);
        Assert.Equal([scena.Marka], marki);
    }

    [Fact]
    public async Task Sazdavane_sas_spisaci_pravi_palniya_nabor()
    {
        var scena = await ScenaAsync("nb2");

        var produkt = await SazdayAsync(
            scena, "Писалка nb2", "nb2-pisalka",
            kategorii: [scena.Kategoriya, scena.VtoraKategoriya],
            marki: [scena.Marka, scena.VtoraMarka]);

        var (kategorii, marki) = await VrazkiAsync(produkt.Id);

        Assert.Equal([scena.Kategoriya, scena.VtoraKategoriya], Podredeni(kategorii));
        Assert.Equal([scena.Marka, scena.VtoraMarka], Podredeni(marki));
        Assert.Equal(Podredeni(kategorii), Podredeni(produkt.CategoryIds!));
        Assert.Equal(Podredeni(marki), Podredeni(produkt.BrandIds!));
    }

    [Fact]
    public async Task Dublikatite_v_spisaka_pishat_po_edin_red()
    {
        var scena = await ScenaAsync("nb3");

        var produkt = await SazdayAsync(
            scena, "Писалка nb3", "nb3-pisalka",
            kategorii: [scena.Kategoriya, scena.Kategoriya, scena.VtoraKategoriya],
            marki: [scena.Marka, scena.Marka]);

        var (kategorii, marki) = await VrazkiAsync(produkt.Id);

        Assert.Equal(2, kategorii.Count);
        Assert.Single(marki);
    }

    /// <summary>Копието строи връзките от заявката, не остава само с основната (Р180, Р229).</summary>
    [Fact]
    public async Task Kopieto_nosi_naborite_ot_zayavkata()
    {
        var scena = await ScenaAsync("nb4");
        var original = await SazdayAsync(scena, "Оригинал nb4", "nb4-original");

        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post,
            "/api/products",
            new
            {
                name = "Копие nb4",
                slug = "nb4-kopie",
                kind = "Instrument",
                categoryId = scena.Kategoriya,
                brandId = scena.Marka,
                categoryIds = new[] { scena.Kategoriya, scena.VtoraKategoriya },
                brandIds = new[] { scena.Marka, scena.VtoraMarka },
                copyFromId = original.Id,
            },
            scena.Token);

        using var otgovor = await scena.Klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.Created, otgovor.StatusCode);

        var kopie = await otgovor.Content.ReadFromJsonAsync<ProduktDetailTyalo>()
            ?? throw new InvalidOperationException("Копието не върна тяло.");

        var (kategorii, marki) = await VrazkiAsync(kopie.Id);

        Assert.Equal([scena.Kategoriya, scena.VtoraKategoriya], Podredeni(kategorii));
        Assert.Equal([scena.Marka, scena.VtoraMarka], Podredeni(marki));
    }

    // --- Промяна и синхронизация ----------------------------------------------

    [Fact]
    public async Task Update_sinhronizira_maha_samo_svalenite_i_dobavya_novite()
    {
        var scena = await ScenaAsync("nb5");
        var treta = await SazdayKategoriyaAsync(scena, "Трета nb5", "nb5-treta");

        var produkt = await SazdayAsync(
            scena, "Писалка nb5", "nb5-pisalka",
            kategorii: [scena.Kategoriya, scena.VtoraKategoriya]);

        // Втората пада, третата влиза; основната и редът ѝ остават.
        var sled = await PromeniAsync(
            scena, produkt,
            kategorii: [scena.Kategoriya, treta],
            marki: [scena.Marka, scena.VtoraMarka]);

        var (kategorii, marki) = await VrazkiAsync(produkt.Id);

        Assert.Equal(Podredeni([scena.Kategoriya, treta]), Podredeni(kategorii));
        Assert.Equal(Podredeni([scena.Marka, scena.VtoraMarka]), Podredeni(marki));
        Assert.Equal(Podredeni(kategorii), Podredeni(sled.CategoryIds!));
    }

    [Fact]
    public async Task Update_bez_spisaci_svira_nabora_do_osnovnata()
    {
        var scena = await ScenaAsync("nb6");

        var produkt = await SazdayAsync(
            scena, "Писалка nb6", "nb6-pisalka",
            kategorii: [scena.Kategoriya, scena.VtoraKategoriya],
            marki: [scena.Marka, scena.VtoraMarka]);

        // `null` значи „само основната“ (Р230): старата форма без списъци
        // остава валидна и подрязва набора до колоните.
        var sled = await PromeniAsync(scena, produkt, kategorii: null, marki: null);

        Assert.NotNull(sled.CategoryIds);
        Assert.NotNull(sled.BrandIds);
        Assert.Equal([scena.Kategoriya], sled.CategoryIds);
        Assert.Equal([scena.Marka], sled.BrandIds);

        var (kategorii, marki) = await VrazkiAsync(produkt.Id);

        Assert.Equal([scena.Kategoriya], kategorii);
        Assert.Equal([scena.Marka], marki);
    }

    [Fact]
    public async Task Naborat_e_na_produkt_i_ne_pipa_drugiya()
    {
        var scena = await ScenaAsync("nb7");

        var parvi = await SazdayAsync(
            scena, "Първи nb7", "nb7-parvi",
            kategorii: [scena.Kategoriya, scena.VtoraKategoriya]);

        var vtori = await SazdayAsync(
            scena, "Втори nb7", "nb7-vtori",
            kategorii: [scena.Kategoriya, scena.VtoraKategoriya]);

        // Първият сваля втората категория — наборът на втория не мърда,
        // макар тя да е основна там… не е: основните са едни, наборите са на
        // продукт. Проверява се точно изолацията между двата продукта.
        await PromeniAsync(scena, parvi, kategorii: [scena.Kategoriya], marki: null);

        var (naVtoriya, _) = await VrazkiAsync(vtori.Id);

        Assert.Equal(
            Podredeni([scena.Kategoriya, scena.VtoraKategoriya]),
            Podredeni(naVtoriya));
    }

    /// <summary>Серията виси на ОСНОВНАТА марка: смяната ѝ без изчистена серия е отказ.</summary>
    [Fact]
    public async Task Seriya_pri_smenena_osnovna_marka_e_otkaz_a_s_izchistena_minava()
    {
        var scena = await ScenaAsync("nb8");
        var produkt = await SazdayAsync(scena, "Писалка nb8", "nb8-pisalka", seriya: scena.Seriya);

        // Основната марка става втората, серията остава → отказ.
        using var sas = TyaloZaPromyana(
            scena, produkt, scena.VtoraMarka, scena.Seriya,
            kategorii: null, marki: [scena.Marka, scena.VtoraMarka]);

        using var otkaz = await scena.Klient.SendAsync(sas);

        // „series.not_found“ е 404 по TaxonomyStatus, както при една марка.
        Assert.Equal(HttpStatusCode.NotFound, otkaz.StatusCode);

        var tyalo = await otkaz.Content.ReadFromJsonAsync<OtkazTyalo>();

        Assert.Equal("series.not_found", tyalo?.Code);

        // С изчистена серия същата смяна минава.
        using var bez = TyaloZaPromyana(
            scena, produkt, scena.VtoraMarka, null,
            kategorii: null, marki: [scena.Marka, scena.VtoraMarka]);

        using var uspeh = await scena.Klient.SendAsync(bez);

        Assert.Equal(HttpStatusCode.OK, uspeh.StatusCode);
    }

    // --- Отказите на валидатора и проверките ----------------------------------

    [Fact]
    public async Task Prazen_spisak_kategorii_e_otkaz_po_pole()
    {
        var scena = await ScenaAsync("nb9");
        var produkt = await SazdayAsync(scena, "Писалка nb9", "nb9-pisalka");

        using var zayavka = TyaloZaPromyana(
            scena, produkt, scena.Marka, null, kategorii: [], marki: null);

        using var otkaz = await scena.Klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.BadRequest, otkaz.StatusCode);

        var tyalo = await otkaz.Content.ReadFromJsonAsync<OtkazTyalo>();

        // Ключът е както го дава валидаторът: панелът сам прави малка първата
        // буква (както при „Pricing.“).
        Assert.NotNull(tyalo?.Errors);
        Assert.Equal(["Избери поне една категория."], tyalo.Errors["CategoryIds"]);
    }

    [Fact]
    public async Task Prazen_spisak_marki_e_otkaz_po_pole()
    {
        var scena = await ScenaAsync("nb10");
        var produkt = await SazdayAsync(scena, "Писалка nb10", "nb10-pisalka");

        using var zayavka = TyaloZaPromyana(
            scena, produkt, scena.Marka, null, kategorii: null, marki: []);

        using var otkaz = await scena.Klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.BadRequest, otkaz.StatusCode);

        var tyalo = await otkaz.Content.ReadFromJsonAsync<OtkazTyalo>();

        Assert.NotNull(tyalo?.Errors);
        Assert.Equal(["Избери поне една марка."], tyalo.Errors["BrandIds"]);
    }

    [Fact]
    public async Task Osnovna_izvan_spisaka_e_otkaz_po_pole()
    {
        var scena = await ScenaAsync("nb11");
        var produkt = await SazdayAsync(scena, "Писалка nb11", "nb11-pisalka");

        using var zayavka = TyaloZaPromyana(
            scena, produkt, scena.Marka, null,
            kategorii: [scena.VtoraKategoriya], marki: [scena.VtoraMarka]);

        using var otkaz = await scena.Klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.BadRequest, otkaz.StatusCode);

        var tyalo = await otkaz.Content.ReadFromJsonAsync<OtkazTyalo>();

        Assert.NotNull(tyalo?.Errors);
        Assert.Equal(
            ["Основната категория трябва да е сред избраните."],
            tyalo.Errors["CategoryIds"]);
        Assert.Equal(
            ["Основната марка трябва да е сред избраните."],
            tyalo.Errors["BrandIds"]);
    }

    [Fact]
    public async Task Nepoznato_id_v_spisaka_nosi_zavarenite_kodove()
    {
        var scena = await ScenaAsync("nb12");
        var produkt = await SazdayAsync(scena, "Писалка nb12", "nb12-pisalka");

        using var kategoriyna = TyaloZaPromyana(
            scena, produkt, scena.Marka, null,
            kategorii: [scena.Kategoriya, Guid.NewGuid()], marki: null);

        using var otkaz = await scena.Klient.SendAsync(kategoriyna);

        Assert.Equal(HttpStatusCode.NotFound, otkaz.StatusCode);
        Assert.Equal(
            "category.not_found",
            (await otkaz.Content.ReadFromJsonAsync<OtkazTyalo>())?.Code);

        using var markova = TyaloZaPromyana(
            scena, produkt, scena.Marka, null,
            kategorii: null, marki: [scena.Marka, Guid.NewGuid()]);

        using var otkaz2 = await scena.Klient.SendAsync(markova);

        Assert.Equal(HttpStatusCode.NotFound, otkaz2.StatusCode);
        Assert.Equal(
            "brand.not_found",
            (await otkaz2.Content.ReadFromJsonAsync<OtkazTyalo>())?.Code);
    }

    // --- Изтриването на термини брои и връзките --------------------------------

    [Fact]
    public async Task Kategoriya_pri_produkt_samo_po_vrazka_ne_se_trie()
    {
        var scena = await ScenaAsync("nb13");

        await SazdayAsync(
            scena, "Писалка nb13", "nb13-pisalka",
            kategorii: [scena.Kategoriya, scena.VtoraKategoriya]);

        // Втората категория не е основна на никого — държи я само връзката.
        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Delete, $"/api/categories/{scena.VtoraKategoriya}",
            accessToken: scena.Token);

        using var otkaz = await scena.Klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.Conflict, otkaz.StatusCode);

        var tyalo = await otkaz.Content.ReadFromJsonAsync<OtkazTyalo>();

        Assert.Equal("category.has_products", tyalo?.Code);
    }

    [Fact]
    public async Task Marka_pri_produkt_samo_po_vrazka_ne_se_trie()
    {
        var scena = await ScenaAsync("nb14");

        await SazdayAsync(
            scena, "Писалка nb14", "nb14-pisalka",
            marki: [scena.Marka, scena.VtoraMarka]);

        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Delete, $"/api/brands/{scena.VtoraMarka}",
            accessToken: scena.Token);

        using var otkaz = await scena.Klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.Conflict, otkaz.StatusCode);

        var tyalo = await otkaz.Content.ReadFromJsonAsync<OtkazTyalo>();

        Assert.Equal("brand.has_products", tyalo?.Code);
    }

    /// <summary>Свалена връзка освобождава термина за изтриване.</summary>
    [Fact]
    public async Task Svalena_vrazka_puska_iztrivaneto()
    {
        var scena = await ScenaAsync("nb15");

        var produkt = await SazdayAsync(
            scena, "Писалка nb15", "nb15-pisalka",
            kategorii: [scena.Kategoriya, scena.VtoraKategoriya]);

        await PromeniAsync(scena, produkt, kategorii: [scena.Kategoriya], marki: null);

        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Delete, $"/api/categories/{scena.VtoraKategoriya}",
            accessToken: scena.Token);

        using var otgovor = await scena.Klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.NoContent, otgovor.StatusCode);
    }

    // --- Одитът и сийдърът ------------------------------------------------------

    /// <summary>
    /// Завареното: дневникът пази промените по колоните на продукта — смяната
    /// на основната категория се вижда. Наборите, като таговете, не пишат
    /// свои редове.
    /// </summary>
    [Fact]
    public async Task Oditat_pishe_smyanata_na_osnovnata()
    {
        var scena = await ScenaAsync("nb16");
        var produkt = await SazdayAsync(scena, "Писалка nb16", "nb16-pisalka");

        using var zayavka = TyaloZaPromyana(
            scena, produkt, scena.Marka, null,
            kategoriya: scena.VtoraKategoriya,
            kategorii: [scena.Kategoriya, scena.VtoraKategoriya],
            marki: null);

        using var otgovor = await scena.Klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        var promeni = await _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();

            return await baza.AuditLogs
                .Where(red => red.Action == "product.updated"
                    && red.EntityId == produkt.Id.ToString())
                .OrderByDescending(red => red.OccurredAt)
                .Select(red => red.Changes)
                .FirstOrDefaultAsync();
        });

        Assert.NotNull(promeni);
        Assert.Contains("CategoryId", promeni);
    }

    /// <summary>
    /// Сийдърът пише връзките (И12): чиста база с демо каталог без тях чупи
    /// инварианта „основната е сред връзките“ още преди първия тест. Своя
    /// база, като `Demo_katalogat_zapochva_s_nachalo`: демо каталогът би
    /// разместил броячите на каталожните тестове.
    /// </summary>
    [Fact]
    public async Task Demo_katalogat_pishe_vrazkite()
    {
        await using var baza = MigrationM0021Tests.NovaBaza("PeroDb_Test_DemoNabori");

        await baza.Database.EnsureDeletedAsync();

        try
        {
            await baza.Database.MigrateAsync();
            await DemoKatalogSeeder.SeedAsync(baza, NullLogger.Instance);

            var produkti = await baza.Products.CountAsync();

            Assert.True(produkti > 0);
            Assert.Equal(produkti, await baza.ProductCategories.CountAsync());
            Assert.Equal(produkti, await baza.ProductBrands.CountAsync());

            // Инвариантът: основната е сред връзките, за всеки продукт.
            Assert.Equal(0, await baza.Products.CountAsync(produkt =>
                !baza.ProductCategories.Any(vrazka =>
                    vrazka.ProductId == produkt.Id && vrazka.CategoryId == produkt.CategoryId)));
            Assert.Equal(0, await baza.Products.CountAsync(produkt =>
                !baza.ProductBrands.Any(vrazka =>
                    vrazka.ProductId == produkt.Id && vrazka.BrandId == produkt.BrandId)));
        }
        finally
        {
            await baza.Database.EnsureDeletedAsync();
        }
    }

    // --- Помощници --------------------------------------------------------------

    private sealed record Scena(
        HttpClient Klient,
        string Token,
        Guid Kategoriya,
        Guid VtoraKategoriya,
        Guid Marka,
        Guid VtoraMarka,
        Guid Seriya);

    private sealed record OtkazTyalo(string? Code, Dictionary<string, string[]>? Errors);

    private async Task<Scena> ScenaAsync(string prefiks)
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.AdminImeyl);
        var token = sesiya.AccessToken;

        var scena = new Scena(
            klient,
            token,
            await SazdayKategoriyaAsync(klient, token, $"Категория {prefiks}", $"{prefiks}-kat"),
            await SazdayKategoriyaAsync(klient, token, $"Втора {prefiks}", $"{prefiks}-vtora"),
            await SazdayMarkaAsync(klient, token, $"Марка {prefiks}", $"{prefiks}-marka"),
            await SazdayMarkaAsync(klient, token, $"Втора марка {prefiks}", $"{prefiks}-vtora-marka"),
            Guid.Empty);

        return scena with
        {
            Seriya = await SazdaySeriyaAsync(
                klient, token, scena.Marka, $"Серия {prefiks}", $"{prefiks}-seriya"),
        };
    }

    private Task<Guid> SazdayKategoriyaAsync(Scena scena, string ime, string slug) =>
        SazdayKategoriyaAsync(scena.Klient, scena.Token, ime, slug);

    private static async Task<Guid> SazdayKategoriyaAsync(
        HttpClient klient, string token, string ime, string slug)
    {
        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post, "/api/categories",
            new { parentId = (Guid?)null, name = ime, slug }, token);

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.Created, otgovor.StatusCode);

        var tyalo = await otgovor.Content.ReadFromJsonAsync<KategoriyaDetailTyalo>()
            ?? throw new InvalidOperationException("Категорията не върна тяло.");

        return tyalo.Id;
    }

    private static async Task<Guid> SazdayMarkaAsync(
        HttpClient klient, string token, string ime, string slug)
    {
        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post, "/api/brands", new { name = ime, slug }, token);

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.Created, otgovor.StatusCode);

        var tyalo = await otgovor.Content.ReadFromJsonAsync<MarkaDetailTyalo>()
            ?? throw new InvalidOperationException("Марката не върна тяло.");

        return tyalo.Id;
    }

    private static async Task<Guid> SazdaySeriyaAsync(
        HttpClient klient, string token, Guid marka, string ime, string slug)
    {
        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post, $"/api/brands/{marka}/series", new { name = ime, slug }, token);

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.Created, otgovor.StatusCode);

        var tyalo = await otgovor.Content.ReadFromJsonAsync<SeriyaDetailTyalo>()
            ?? throw new InvalidOperationException("Серията не върна тяло.");

        return tyalo.Id;
    }

    private static async Task<ProduktDetailTyalo> SazdayAsync(
        Scena scena,
        string ime,
        string slug,
        Guid[]? kategorii = null,
        Guid[]? marki = null,
        Guid? seriya = null)
    {
        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post,
            "/api/products",
            new
            {
                name = ime,
                slug,
                kind = "Instrument",
                categoryId = scena.Kategoriya,
                brandId = scena.Marka,
                productSeriesId = seriya,
                categoryIds = kategorii,
                brandIds = marki,
            },
            scena.Token);

        using var otgovor = await scena.Klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.Created, otgovor.StatusCode);

        return await otgovor.Content.ReadFromJsonAsync<ProduktDetailTyalo>()
            ?? throw new InvalidOperationException("Продуктът не върна тяло.");
    }

    /// <summary>PUT с непипнати другите полета, както ги е върнал записът.</summary>
    private static HttpRequestMessage TyaloZaPromyana(
        Scena scena,
        ProduktDetailTyalo produkt,
        Guid marka,
        Guid? seriya,
        Guid[]? kategorii,
        Guid[]? marki,
        Guid? kategoriya = null) =>
        TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Put,
            $"/api/products/{produkt.Id}",
            new
            {
                name = produkt.Name,
                slug = produkt.Slug,
                kind = produkt.Kind,
                categoryId = kategoriya ?? produkt.CategoryId,
                brandId = marka,
                productSeriesId = seriya,
                shortDescription = produkt.ShortDescription,
                description = produkt.Description,
                categoryIds = kategorii,
                brandIds = marki,
            },
            scena.Token);

    private static async Task<ProduktDetailTyalo> PromeniAsync(
        Scena scena,
        ProduktDetailTyalo produkt,
        Guid[]? kategorii,
        Guid[]? marki)
    {
        using var zayavka = TyaloZaPromyana(
            scena, produkt, produkt.BrandId, produkt.ProductSeriesId, kategorii, marki);

        using var otgovor = await scena.Klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        return await otgovor.Content.ReadFromJsonAsync<ProduktDetailTyalo>()
            ?? throw new InvalidOperationException("Промяната не върна тяло.");
    }

    private async Task<(List<Guid> Kategorii, List<Guid> Marki)> VrazkiAsync(Guid produkt) =>
        await _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();

            var kategorii = await baza.ProductCategories
                .Where(vrazka => vrazka.ProductId == produkt)
                .Select(vrazka => vrazka.CategoryId)
                .ToListAsync();

            var marki = await baza.ProductBrands
                .Where(vrazka => vrazka.ProductId == produkt)
                .Select(vrazka => vrazka.BrandId)
                .ToListAsync();

            return (kategorii, marki);
        });

    private static Guid[] Podredeni(IEnumerable<Guid> idta) => [.. idta.OrderBy(id => id)];
}
