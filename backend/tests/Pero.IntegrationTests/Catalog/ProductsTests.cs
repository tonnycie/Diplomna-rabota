using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Pero.Domain.Catalog;
using Pero.Infrastructure.Persistence;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests.Catalog;

/// <summary>
/// Продуктите (Етап 5.3): създаване, промяна, публикуване и отказите около
/// тях. Вариантите, галерията и спецификациите имат свои тестове в 5.4 и 5.5.
///
/// Всеки тест пише със свой префикс: адресите и артикулните номера са
/// уникални в целия магазин.
/// </summary>
[Collection(ApiCollection.Ime)]
public class ProductsTests
{
    private readonly PeroApiFactory _fabrika;

    public ProductsTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    [Fact]
    public async Task Produktat_se_sazdava_kato_chernova_s_edin_variant()
    {
        var (klient, token) = await AdminAsync();
        var osnova = await OsnovaAsync(klient, token, "pr1");

        var produkt = await SazdayAsync(klient, token, osnova, "Parker Sonnet pr1", "pr1-sonnet");

        Assert.Equal("Draft", produkt.Status);
        Assert.Null(produkt.PublishedAt);

        // Всеки продукт има поне един вариант (Р40) — създава се заедно с него.
        var varianti = await _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();

            return await Task.FromResult(baza.ProductVariants
                .Count(variant => variant.ProductId == produkt.Id));
        });

        Assert.Equal(1, varianti);
    }

    [Fact]
    public async Task Nepalen_produkt_ne_se_publikuva_i_lipsite_se_izbroyavat()
    {
        var (klient, token) = await AdminAsync();
        var osnova = await OsnovaAsync(klient, token, "pr2");

        // Само име, категория и марка: липсват описанията, снимката,
        // производителят, отговорното лице и цената.
        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post,
            "/api/products",
            new
            {
                name = "Непълен pr2",
                slug = "pr2-nepalen",
                kind = "Instrument",
                categoryId = osnova.Kategoriya,
                brandId = osnova.Marka,
            },
            token);

        using var sazdaden = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.Created, sazdaden.StatusCode);

        var produkt = await sazdaden.Content.ReadFromJsonAsync<ProduktDetailTyalo>()
            ?? throw new InvalidOperationException("Продуктът не върна тяло.");

        Assert.NotEmpty(produkt.PublishGaps);

        using var opit = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Post, $"/api/products/{produkt.Id}/publish", accessToken: token);

        using var otkaz = await klient.SendAsync(opit);

        Assert.Equal(HttpStatusCode.BadRequest, otkaz.StatusCode);

        // Тялото се чете ВЕДНЪЖ: потокът е еднократен, а отказът носи и
        // кода, и липсите по поле — в същата форма като грешките от
        // валидатора, за да ги чете панелът с един и същ код.
        var otkazTyalo = await otkaz.Content.ReadFromJsonAsync<OtkazTyalo>();

        Assert.Equal("product.incomplete", otkazTyalo?.Code);
        Assert.NotNull(otkazTyalo?.Errors);
        Assert.Contains("shortDescription", otkazTyalo.Errors.Keys);
        Assert.Contains("description", otkazTyalo.Errors.Keys);
        Assert.Contains("images", otkazTyalo.Errors.Keys);
        Assert.Contains("manufacturer", otkazTyalo.Errors.Keys);
        Assert.Contains("euResponsible", otkazTyalo.Errors.Keys);
        Assert.Contains("variants", otkazTyalo.Errors.Keys);

        // Продуктът остава чернова: отказаното публикуване не пипа нищо.
        var sled = await ProchetiAsync(klient, token, produkt.Id);

        Assert.Equal("Draft", sled.Status);
    }

    [Fact]
    public async Task Sled_popalvane_publikuvaneto_minava()
    {
        var (klient, token) = await AdminAsync();
        var osnova = await OsnovaAsync(klient, token, "pr3");

        // Артикулният номер е условие за публикуване (Р42): без него тестът
        // щеше да провери само че правилото отказва.
        var produkt = await SazdayAsync(
            klient, token, osnova, "Пълен pr3", "pr3-palen", sku: "PR3-0001");

        // Галерията получава крайна точка в 5.5, затова редът влиза направо
        // през базата. Проверката е за ПРАВИЛОТО за публикуване, не за
        // галерията.
        await _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();

            baza.ProductImages.Add(new ProductImage
            {
                Id = Guid.CreateVersion7(),
                ProductId = produkt.Id,
                MediaAssetId = Guid.CreateVersion7(),
                SortOrder = 0,
                Role = ProductImageRole.Main,
            });

            await baza.SaveChangesAsync();
        });

        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Post, $"/api/products/{produkt.Id}/publish", accessToken: token);

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        var publikuvan = await otgovor.Content.ReadFromJsonAsync<ProduktDetailTyalo>()
            ?? throw new InvalidOperationException("Публикуването не върна тяло.");

        Assert.Equal("Published", publikuvan.Status);
        Assert.NotNull(publikuvan.PublishedAt);
        Assert.Empty(publikuvan.PublishGaps);
    }

    [Fact]
    public async Task Svalyaneto_ot_prodazhba_pravi_skrit_ne_chernova()
    {
        var (klient, token) = await AdminAsync();
        var osnova = await OsnovaAsync(klient, token, "pr4");
        var produkt = await SazdayAsync(klient, token, osnova, "За скриване pr4", "pr4-skrit");

        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Post, $"/api/products/{produkt.Id}/unpublish", accessToken: token);

        using var otgovor = await klient.SendAsync(zayavka);

        otgovor.EnsureSuccessStatusCode();

        var sled = await otgovor.Content.ReadFromJsonAsync<ProduktDetailTyalo>();

        // „Скрит“, не „чернова“: адресът е бил в индекса и Етап 8 ще връща
        // 410 за него, не 404. Две състояния не биха различили двете.
        Assert.Equal("Hidden", sled?.Status);
    }

    [Fact]
    public async Task Smyana_na_adres_pravi_prenasochvane()
    {
        var (klient, token) = await AdminAsync();
        var osnova = await OsnovaAsync(klient, token, "pr5");
        var produkt = await SazdayAsync(klient, token, osnova, "За преместване pr5", "pr5-star");

        await PromeniAsync(klient, token, produkt, slug: "pr5-nov");

        var prenasochvane = await _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();

            return await Task.FromResult(baza.UrlRedirects
                .FirstOrDefault(red => red.FromPath == "/produkt/pr5-star"));
        });

        Assert.NotNull(prenasochvane);
        Assert.Equal("/produkt/pr5-nov", prenasochvane.ToPath);
    }

    [Fact]
    public async Task Dva_produkta_s_edin_adres_se_otkazvat()
    {
        var (klient, token) = await AdminAsync();
        var osnova = await OsnovaAsync(klient, token, "pr6");

        await SazdayAsync(klient, token, osnova, "Първи pr6", "pr6-edin");

        var (kod, problem) = await OpitayAsync(klient, token, new
        {
            name = "Втори pr6",
            slug = "pr6-edin",
            kind = "Instrument",
            categoryId = osnova.Kategoriya,
            brandId = osnova.Marka,
        });

        Assert.Equal(HttpStatusCode.Conflict, kod);
        Assert.Equal("taxonomy.slug_taken", problem?.Code);
    }

    [Fact]
    public async Task Dva_artikula_s_edin_nomer_se_otkazvat()
    {
        var (klient, token) = await AdminAsync();
        var osnova = await OsnovaAsync(klient, token, "pr7");

        await SazdayAsync(klient, token, osnova, "С номер pr7", "pr7-edin", sku: "PR7-0001");

        var (kod, problem) = await OpitayAsync(klient, token, new
        {
            name = "Втори с номер pr7",
            slug = "pr7-dva",
            kind = "Instrument",
            categoryId = osnova.Kategoriya,
            brandId = osnova.Marka,
            sku = "PR7-0001",
        });

        // Артикулният номер е уникален в целия магазин: той влиза във
        // фийдовете и е видим на страницата.
        Assert.Equal(HttpStatusCode.Conflict, kod);
        Assert.Equal("product.sku_taken", problem?.Code);
    }

    [Fact]
    public async Task Dve_chernovi_bez_nomer_se_pozvolyavat()
    {
        var (klient, token) = await AdminAsync();
        var osnova = await OsnovaAsync(klient, token, "pr8");

        await SazdayAsync(klient, token, osnova, "Без номер един pr8", "pr8-edin");
        await SazdayAsync(klient, token, osnova, "Без номер два pr8", "pr8-dva");

        // Филтрираният уникален индекс пази точно това: SQL Server брои два
        // NULL-а за еднакви, значи без филтъра втората чернова би паднала.
        var bezNomer = await _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();

            return await Task.FromResult(baza.ProductVariants
                .Count(variant => variant.Sku == null));
        });

        Assert.True(bezNomer >= 2, "chernovi bez nomer: " + bezNomer);
    }

    [Fact]
    public async Task Opisanieto_se_zapisva_izchisteno()
    {
        var (klient, token) = await AdminAsync();
        var osnova = await OsnovaAsync(klient, token, "pr9");

        var produkt = await SazdayAsync(
            klient,
            token,
            osnova,
            "С описание pr9",
            "pr9-opisanie",
            opisanie: "<p onclick=\"alert(1)\">Злато <strong>18K</strong></p>"
                + "<script>alert(2)</script><div>и лак</div>");

        // Изчистването е в домейна и има свои единични тестове; тук се
        // проверява, че минава по ПЪТЯ — заявка, услуга, база, отговор.
        Assert.DoesNotContain("script", produkt.Description, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("onclick", produkt.Description, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("<strong>18K</strong>", produkt.Description, StringComparison.Ordinal);
        Assert.Contains("и лак", produkt.Description, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Kategoriya_marka_i_seriya_s_produkti_ne_se_triyat()
    {
        var (klient, token) = await AdminAsync();
        var osnova = await OsnovaAsync(klient, token, "pr10");

        await SazdayAsync(
            klient, token, osnova, "Държи ги pr10", "pr10-darzhi", seriya: osnova.Seriya);

        // Марка БЕЗ серия: инак първата преграда е „brand.has_series“ и
        // проверката за продукти не стига да се задейства.
        var bezSeriya = await SazdayMarkaAsync(
            klient, token, "Марка без серия pr10", "pr10-bez-seriya");

        await SazdayAsync(
            klient,
            token,
            osnova with { Marka = bezSeriya },
            "На марка без серия pr10",
            "pr10-bez-seriya-produkt");

        var kategoriya = await IztriyAsync(klient, token, $"/api/categories/{osnova.Kategoriya}");
        var marka = await IztriyAsync(klient, token, $"/api/brands/{bezSeriya}");
        var seriya = await IztriyAsync(klient, token, $"/api/series/{osnova.Seriya}");

        // Чуждите ключове са `Restrict`, значи без тези проверки изтриването
        // би гръмнало с изключение от базата — тоест 500 вместо обяснение.
        Assert.Equal(HttpStatusCode.Conflict, kategoriya.Kod);
        Assert.Equal("category.has_products", kategoriya.Problem?.Code);

        Assert.Equal(HttpStatusCode.Conflict, marka.Kod);
        Assert.Equal("brand.has_products", marka.Problem?.Code);

        Assert.Equal(HttpStatusCode.Conflict, seriya.Kod);
        Assert.Equal("series.has_products", seriya.Problem?.Code);
    }

    [Fact]
    public async Task Filtarat_po_kategoriya_hvashta_i_podkategoriite()
    {
        var (klient, token) = await AdminAsync();
        var osnova = await OsnovaAsync(klient, token, "pr11");

        var dete = await SazdayKategoriyaAsync(
            klient, token, "Поддете pr11", "pr11-dete", osnova.Kategoriya);

        await SazdayAsync(klient, token, osnova, "В родителя pr11", "pr11-roditel");
        await SazdayAsync(
            klient, token, osnova with { Kategoriya = dete }, "В детето pr11", "pr11-v-dete");

        var samo = await TarsiAsync(klient, token, $"categoryId={osnova.Kategoriya}");
        var sPoddarvo = await TarsiAsync(
            klient, token, $"categoryId={osnova.Kategoriya}&includeSubcategories=true");

        // Без поддървото филтърът „Писалки“ скрива всичко в „Писалки / Lamy“,
        // тоест лъже при всяко дърво с две нива.
        Assert.Equal(1, samo.Total);
        Assert.Equal(2, sPoddarvo.Total);
    }

    [Fact]
    public async Task Nepoznato_pole_za_podredba_se_otkazva()
    {
        var (klient, token) = await AdminAsync();

        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get, "/api/products?sort=price_desc", accessToken: token);

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
    }

    [Fact]
    public async Task Graviraneto_iska_limit_i_cena()
    {
        var (klient, token) = await AdminAsync();
        var osnova = await OsnovaAsync(klient, token, "pr12");

        var (kod, _) = await OpitayAsync(klient, token, new
        {
            name = "С гравиране pr12",
            slug = "pr12-gravirane",
            kind = "Instrument",
            categoryId = osnova.Kategoriya,
            brandId = osnova.Marka,
            engravingAllowed = true,
        });

        Assert.Equal(HttpStatusCode.BadRequest, kod);
    }

    [Fact]
    public async Task Redaktorat_chete_produktite_no_ne_gi_promenya()
    {
        var (klient, token) = await AdminAsync();
        var osnova = await OsnovaAsync(klient, token, "pr13");
        var produkt = await SazdayAsync(klient, token, osnova, "За редактора pr13", "pr13-red");

        var sesiya = await klient.VlezAsync(PeroApiFactory.RedaktorImeyl);

        using var chete = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get, $"/api/products/{produkt.Id}", accessToken: sesiya.AccessToken);

        using var otgovorChete = await klient.SendAsync(chete);

        using var pishe = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Post,
            $"/api/products/{produkt.Id}/publish",
            accessToken: sesiya.AccessToken);

        using var otgovorPishe = await klient.SendAsync(pishe);

        Assert.Equal(HttpStatusCode.OK, otgovorChete.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, otgovorPishe.StatusCode);
    }

    [Fact]
    public async Task Spisakat_priema_dvesta_reda_a_dvesta_i_edin_ne()
    {
        var (klient, token) = await AdminAsync();

        var stranica = await TarsiAsync(klient, token, "pageSize=200");

        Assert.Equal(200, stranica.PageSize);

        using var nad = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get, "/api/products?pageSize=201", accessToken: token);

        using var otkaz = await klient.SendAsync(nad);

        Assert.Equal(HttpStatusCode.BadRequest, otkaz.StatusCode);
    }

    [Fact]
    public async Task Tretiyat_produkt_e_na_vtora_stranica_pri_razmer_dve()
    {
        var (klient, token) = await AdminAsync();
        var osnova = await OsnovaAsync(klient, token, "pr16");

        await SazdayAsync(klient, token, osnova, "Ред А pr16", "pr16-a");
        await SazdayAsync(klient, token, osnova, "Ред Б pr16", "pr16-b");
        await SazdayAsync(klient, token, osnova, "Ред В pr16", "pr16-v");

        var parva = await TarsiAsync(klient, token, "search=pr16&sort=name&pageSize=2&page=1");
        var vtora = await TarsiAsync(klient, token, "search=pr16&sort=name&pageSize=2&page=2");

        Assert.Equal(3, parva.Total);
        Assert.Equal(2, parva.Pages);
        Assert.Equal(
            new[] { "Ред А pr16", "Ред Б pr16" },
            parva.Items.Select(red => red.Name).ToArray());
        Assert.Equal(["Ред В pr16"], vtora.Items.Select(red => red.Name).ToArray());
    }

    [Fact]
    public async Task Redat_nosi_nomerata_etiketite_i_SEO_poletata()
    {
        var (klient, token) = await AdminAsync();
        var osnova = await OsnovaAsync(klient, token, "pr17");
        var produkt = await SazdayAsync(klient, token, osnova, "Пълен ред pr17", "pr17-palen");

        // Направо в базата: подредбата на вариантите и изключеният таг са
        // законни състояния, но през крайните точки са десет заявки.
        await _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();

            var zapis = baza.Products.Single(red => red.Id == produkt.Id);

            zapis.MetaTitle = "SEO заглавие pr17";
            zapis.MetaDescription = "SEO описание pr17";

            // Първият вариант идва със самия продукт: без номер, на място 0.
            // Двата на място 1 се делят по ид: SQL Server сравнява първо
            // последната група, затова тя е единствената разлика.
            Variant(baza, produkt.Id, "00000000-0000-0000-0000-000000000172", "PR17-VTORI", 1, true);
            Variant(baza, produkt.Id, "00000000-0000-0000-0000-000000000171", "PR17-PARVI", 1, true);

            // Изключен, но с номер: търсенето го намира, а редът не го брои (Р211).
            Variant(baza, produkt.Id, "00000000-0000-0000-0000-000000000170", "PR17-IZKL", 2, false);

            Tag(baza, produkt.Id, "Ябълка pr17", 1, true);
            Tag(baza, produkt.Id, "Азбука pr17", 1, true);
            Tag(baza, produkt.Id, "Изключен pr17", 0, false);

            await baza.SaveChangesAsync();
        });

        var red = Assert.Single((await TarsiAsync(klient, token, "search=pr17-palen")).Items);

        Assert.Equal("SEO заглавие pr17", red.MetaTitle);
        Assert.Equal("SEO описание pr17", red.MetaDescription);
        Assert.Equal("PR17-PARVI", red.FirstSku);
        Assert.Equal(2, red.SkuCount);
        Assert.Equal(3, red.VariantCount);
        Assert.Equal(["Изключен pr17", "Азбука pr17", "Ябълка pr17"], red.TagNames);
    }

    [Fact]
    public async Task Red_bez_nomer_etiketi_i_SEO_nosi_null_nula_i_prazen_spisak()
    {
        var (klient, token) = await AdminAsync();
        var osnova = await OsnovaAsync(klient, token, "pr18");

        await SazdayAsync(klient, token, osnova, "Празен ред pr18", "pr18-prazen");

        var red = Assert.Single((await TarsiAsync(klient, token, "search=pr18-prazen")).Items);

        Assert.Null(red.MetaTitle);
        Assert.Null(red.MetaDescription);
        Assert.Null(red.FirstSku);
        Assert.Equal(0, red.SkuCount);

        // Празен списък, не липсващо поле: панелът го обхожда без проверка.
        Assert.NotNull(red.TagNames);
        Assert.Empty(red.TagNames);
    }

    // --- Помощници ------------------------------------------------------

    private static void Variant(
        PeroDbContext baza,
        Guid produkt,
        string id,
        string sku,
        int podredba,
        bool aktiven) =>
        baza.ProductVariants.Add(new ProductVariant
        {
            Id = Guid.Parse(id),
            ProductId = produkt,
            Sku = sku,

            // Подписът е уникален в рамките на продукта, а тук няма оси.
            AxisKey = sku,
            Price = 10m,
            Stock = 1,
            IsActive = aktiven,
            SortOrder = podredba,
        });

    private static void Tag(
        PeroDbContext baza,
        Guid produkt,
        string ime,
        int podredba,
        bool aktiven)
    {
        var tag = new Tag
        {
            Id = Guid.CreateVersion7(),
            Name = ime,
            Slug = $"tag-{Guid.CreateVersion7():N}",
            SortOrder = podredba,
            IsActive = aktiven,
        };

        baza.Tags.Add(tag);
        baza.ProductTags.Add(new ProductTag { ProductId = produkt, TagId = tag.Id });
    }

    private sealed record Osnova(Guid Kategoriya, Guid Marka, Guid Seriya);

    private sealed record OtkazTyalo(string? Code, Dictionary<string, string[]>? Errors);

    private async Task<(HttpClient Klient, string Token)> AdminAsync()
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.AdminImeyl);

        return (klient, sesiya.AccessToken);
    }

    /// <summary>Категория, марка и серия — продукт без тях не съществува.</summary>
    private static async Task<Osnova> OsnovaAsync(
        HttpClient klient,
        string token,
        string prefiks)
    {
        var kategoriya = await SazdayKategoriyaAsync(
            klient, token, $"Категория {prefiks}", $"{prefiks}-kategoriya", null);

        var marka = await SazdayMarkaAsync(klient, token, $"Марка {prefiks}", $"{prefiks}-marka");
        var seriya = await SazdaySeriyaAsync(klient, token, marka, $"Серия {prefiks}", $"{prefiks}-seriya");

        return new Osnova(kategoriya, marka, seriya);
    }

    private static async Task<Guid> SazdayKategoriyaAsync(
        HttpClient klient,
        string token,
        string ime,
        string slug,
        Guid? roditel)
    {
        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post, "/api/categories", new { parentId = roditel, name = ime, slug }, token);

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.Created, otgovor.StatusCode);

        var tyalo = await otgovor.Content.ReadFromJsonAsync<KategoriyaDetailTyalo>()
            ?? throw new InvalidOperationException("Категорията не върна тяло.");

        return tyalo.Id;
    }

    private static async Task<Guid> SazdayMarkaAsync(
        HttpClient klient,
        string token,
        string ime,
        string slug)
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
        HttpClient klient,
        string token,
        Guid marka,
        string ime,
        string slug)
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
        HttpClient klient,
        string token,
        Osnova osnova,
        string ime,
        string slug,
        string? sku = null,
        string? opisanie = null,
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
                categoryId = osnova.Kategoriya,
                brandId = osnova.Marka,
                productSeriesId = seriya,
                shortDescription = "Писалка със златно перо и лакиран корпус.",
                description = opisanie ?? "<p>Описание, написано за този магазин.</p>",
                manufacturerName = "Newell Brands",
                manufacturerAddress = "Atlanta, GA, USA",
                euResponsibleName = "Newell Europe",
                euResponsibleAddress = "Hoofddorp, Nederland",
                sku,
                price = 749.00m,
                stock = 3,
            },
            token);

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.Created, otgovor.StatusCode);

        return await otgovor.Content.ReadFromJsonAsync<ProduktDetailTyalo>()
            ?? throw new InvalidOperationException("Продуктът не върна тяло.");
    }

    private static async Task PromeniAsync(
        HttpClient klient,
        string token,
        ProduktDetailTyalo produkt,
        string slug)
    {
        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Put,
            $"/api/products/{produkt.Id}",
            new
            {
                name = produkt.Name,
                slug,
                kind = produkt.Kind,
                categoryId = produkt.CategoryId,
                brandId = produkt.BrandId,
                productSeriesId = produkt.ProductSeriesId,
                shortDescription = produkt.ShortDescription,
                description = produkt.Description,
                manufacturerName = produkt.ManufacturerName,
                manufacturerAddress = produkt.ManufacturerAddress,
                euResponsibleName = produkt.EuResponsibleName,
                euResponsibleAddress = produkt.EuResponsibleAddress,
            },
            token);

        using var otgovor = await klient.SendAsync(zayavka);

        otgovor.EnsureSuccessStatusCode();
    }

    private static async Task<ProduktDetailTyalo> ProchetiAsync(
        HttpClient klient,
        string token,
        Guid id)
    {
        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get, $"/api/products/{id}", accessToken: token);

        using var otgovor = await klient.SendAsync(zayavka);

        otgovor.EnsureSuccessStatusCode();

        return await otgovor.Content.ReadFromJsonAsync<ProduktDetailTyalo>()
            ?? throw new InvalidOperationException("Продуктът не върна тяло.");
    }

    private static async Task<ProduktStranicaTyalo> TarsiAsync(
        HttpClient klient,
        string token,
        string zapitvane)
    {
        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get, $"/api/products?{zapitvane}", accessToken: token);

        using var otgovor = await klient.SendAsync(zayavka);

        otgovor.EnsureSuccessStatusCode();

        return await otgovor.Content.ReadFromJsonAsync<ProduktStranicaTyalo>()
            ?? throw new InvalidOperationException("Списъкът не върна тяло.");
    }

    private static async Task<(HttpStatusCode Kod, ProblemTyalo? Problem)> OpitayAsync(
        HttpClient klient,
        string token,
        object telo)
    {
        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post, "/api/products", telo, token);

        using var otgovor = await klient.SendAsync(zayavka);

        return otgovor.IsSuccessStatusCode
            ? (otgovor.StatusCode, null)
            : (otgovor.StatusCode, await otgovor.ProblemAsync());
    }

    private static async Task<(HttpStatusCode Kod, ProblemTyalo? Problem)> IztriyAsync(
        HttpClient klient,
        string token,
        string pat)
    {
        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Delete, pat, accessToken: token);

        using var otgovor = await klient.SendAsync(zayavka);

        return otgovor.IsSuccessStatusCode
            ? (otgovor.StatusCode, null)
            : (otgovor.StatusCode, await otgovor.ProblemAsync());
    }
}
