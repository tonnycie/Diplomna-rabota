using System.Net;
using System.Net.Http.Json;
using System.Xml.Linq;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pero.Application.Feeds;
using Pero.Domain.Audit;
using Pero.Domain.Catalog;
using Pero.Domain.Feeds;
using Pero.Infrastructure.Persistence;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests.Feeds;

/// <summary>
/// Динамичните фидове (Етап 3): валиден XML/TSV, availability по витрината,
/// token 404, ETag, паралелно генериране без полуфайл, правилото за
/// изчерпаните и броячът „пропуснати“ — тестовете от промпта.
/// </summary>
[Collection(ApiCollection.Ime)]
public class FeedsTests
{
    private const string Prefiks = "fd1";

    private static readonly XNamespace G = "http://base.google.com/ns/1.0";

    private static readonly SemaphoreSlim Vrata = new(1, 1);
    private static Scena? _scena;

    private readonly PeroApiFactory _fabrika;

    public FeedsTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    private sealed record Scena(
        Guid KategoriyaId,
        int SNimkaNomer,
        string SkuCheren,
        string SkuSin,
        string SkuBezSnimka);

    // --- Генерирането и публичната точка ---------------------------------------

    [Fact]
    public async Task Google_fidat_e_validen_XML_s_red_za_variant_i_item_group_id()
    {
        var (klient, token, scena) = await ScenaAsync();

        var feed = await SazdayAsync(klient, token, new
        {
            kind = "Google",
            name = "Google fd1",
            format = "Xml",
            intervalMinutes = 60,
            filters = new { categoryIds = new[] { scena.KategoriyaId } },
        });

        var rezultat = await GenerirayAsync(klient, token, feed.Id);

        // Продуктът със снимка: 2 варианта = 2 реда; без снимка: 1 пропуснат.
        Assert.Equal(2, rezultat.Products);
        Assert.Equal(1, rezultat.Skipped);

        var (xmlTekst, otgovor) = await PublichnoAsync(klient, feed.Url);

        Assert.Equal("application/xml", otgovor.Content.Headers.ContentType?.MediaType);

        var xml = XDocument.Parse(xmlTekst);
        var items = xml.Descendants("item").ToList();

        Assert.Equal(2, items.Count);

        // Ред = вариант, групиран по продукта.
        var grupi = items
            .Select(item => item.Element(G + "item_group_id")!.Value)
            .Distinct()
            .ToList();

        Assert.Single(grupi);
        Assert.Equal(scena.SNimkaNomer.ToString(), grupi[0]);

        // Изчерпаният вариант влиза като out_of_stock (решение 11)…
        var cheren = items.Single(item =>
            item.Element(G + "id")!.Value == scena.SkuCheren);
        var sin = items.Single(item =>
            item.Element(G + "id")!.Value == scena.SkuSin);

        Assert.Equal("in_stock", cheren.Element(G + "availability")!.Value);
        Assert.Equal("out_of_stock", sin.Element(G + "availability")!.Value);

        // …цената е „стойност EUR“, снимката е абсолютен адрес, condition=new.
        Assert.Equal("110.00 EUR", cheren.Element(G + "price")!.Value);
        Assert.StartsWith("http", cheren.Element(G + "image_link")!.Value, StringComparison.Ordinal);
        Assert.Equal("new", cheren.Element(G + "condition")!.Value);
        Assert.Contains("/produkt/", cheren.Element(G + "link")!.Value, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Meta_fidat_pishe_availability_s_interval()
    {
        var (klient, token, scena) = await ScenaAsync();

        var feed = await SazdayAsync(klient, token, new
        {
            kind = "Meta",
            name = "Meta fd1",
            format = "Xml",
            intervalMinutes = 60,
            filters = new { categoryIds = new[] { scena.KategoriyaId } },
        });

        await GenerirayAsync(klient, token, feed.Id);

        var (xmlTekst, _) = await PublichnoAsync(klient, feed.Url);

        Assert.Contains(">in stock<", xmlTekst, StringComparison.Ordinal);
        Assert.Contains(">out of stock<", xmlTekst, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TikTok_TSV_imenuva_kolonata_sku_id()
    {
        var (klient, token, scena) = await ScenaAsync();

        var feed = await SazdayAsync(klient, token, new
        {
            kind = "TikTok",
            name = "TikTok fd1",
            format = "Tsv",
            intervalMinutes = 60,
            filters = new { categoryIds = new[] { scena.KategoriyaId } },
        });

        await GenerirayAsync(klient, token, feed.Id);

        var (tekst, otgovor) = await PublichnoAsync(klient, feed.Url);

        Assert.Equal(
            "text/tab-separated-values",
            otgovor.Content.Headers.ContentType?.MediaType);
        Assert.StartsWith("sku_id\ttitle\t", tekst, StringComparison.Ordinal);
        Assert.Contains(scena.SkuCheren, tekst, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Izklyuchvaneto_na_izcherpanite_gi_mahva_ot_fida()
    {
        var (klient, token, scena) = await ScenaAsync();

        var feed = await SazdayAsync(klient, token, new
        {
            kind = "Google",
            name = "Без изчерпани fd1",
            format = "Xml",
            intervalMinutes = 60,
            filters = new
            {
                categoryIds = new[] { scena.KategoriyaId },
                includeOutOfStock = false,
            },
        });

        var rezultat = await GenerirayAsync(klient, token, feed.Id);

        Assert.Equal(1, rezultat.Products);

        var (xmlTekst, _) = await PublichnoAsync(klient, feed.Url);

        Assert.DoesNotContain(scena.SkuSin, xmlTekst, StringComparison.Ordinal);
    }

    // --- Token и сервирането ------------------------------------------------------

    [Fact]
    public async Task Greshen_ili_spryan_token_e_404()
    {
        var (klient, token, scena) = await ScenaAsync();

        // Валиден по форма, но непознат ключ.
        using var nepoznat = await klient.GetAsync("/feeds/" + FeedToken.Nov());

        Assert.Equal(HttpStatusCode.NotFound, nepoznat.StatusCode);

        // Счупен по форма — пак 404, без да пита базата.
        using var schupen = await klient.GetAsync("/feeds/kratak");

        Assert.Equal(HttpStatusCode.NotFound, schupen.StatusCode);

        // Спрян фид: адресът е жив, но фидът не е.
        var feed = await SazdayAsync(klient, token, new
        {
            kind = "Google",
            name = "Спрян fd1",
            format = "Xml",
            intervalMinutes = 60,
            isActive = false,
            filters = new { categoryIds = new[] { scena.KategoriyaId } },
        });

        var adres = new Uri(feed.Url).PathAndQuery;

        using var spryan = await klient.GetAsync(adres);

        Assert.Equal(HttpStatusCode.NotFound, spryan.StatusCode);
    }

    [Fact]
    public async Task Noviyat_token_pravi_stariya_adres_404()
    {
        var (klient, token, scena) = await ScenaAsync();

        var feed = await SazdayAsync(klient, token, new
        {
            kind = "Google",
            name = "Ротация fd1",
            format = "Xml",
            intervalMinutes = 60,
            filters = new { categoryIds = new[] { scena.KategoriyaId } },
        });

        await GenerirayAsync(klient, token, feed.Id);

        var star = new Uri(feed.Url).PathAndQuery;

        using var rotaciya = await klient.SendAsync(TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post, $"/api/feeds/{feed.Id}/rotate-token", new { }, token));

        Assert.Equal(HttpStatusCode.OK, rotaciya.StatusCode);

        var nov = (await rotaciya.Content.ReadFromJsonAsync<FeedTyalo>())!;

        Assert.NotEqual(feed.Url, nov.Url);

        using var starOtgovor = await klient.GetAsync(star);

        Assert.Equal(HttpStatusCode.NotFound, starOtgovor.StatusCode);

        var (_, novOtgovor) = await PublichnoAsync(klient, nov.Url);

        Assert.Equal(HttpStatusCode.OK, novOtgovor.StatusCode);
    }

    [Fact]
    public async Task ETag_dava_304_a_vsyako_teglene_pishe_red_v_loga()
    {
        var (klient, token, scena) = await ScenaAsync();

        var feed = await SazdayAsync(klient, token, new
        {
            kind = "Google",
            name = "ETag fd1",
            format = "Xml",
            intervalMinutes = 60,
            filters = new { categoryIds = new[] { scena.KategoriyaId } },
        });

        await GenerirayAsync(klient, token, feed.Id);

        var adres = new Uri(feed.Url).PathAndQuery;

        using var parvi = await klient.GetAsync(adres);

        Assert.Equal(HttpStatusCode.OK, parvi.StatusCode);

        var etag = parvi.Headers.ETag?.Tag;

        Assert.NotNull(etag);
        Assert.NotNull(parvi.Content.Headers.LastModified);

        using var vtoraZayavka = new HttpRequestMessage(HttpMethod.Get, adres);

        vtoraZayavka.Headers.TryAddWithoutValidation("If-None-Match", etag);

        using var vtori = await klient.SendAsync(vtoraZayavka);

        Assert.Equal(HttpStatusCode.NotModified, vtori.StatusCode);

        // Логът: ред за всяко теглене — 200 с байтовете, 304 с нула.
        var redove = await _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();

            return await baza.FeedFetchLogs
                .AsNoTracking()
                .Where(red => red.FeedId == feed.Id)
                .OrderBy(red => red.FetchedAt)
                .ToListAsync();
        });

        Assert.Equal(2, redove.Count);
        Assert.Equal(200, redove[0].StatusCode);
        Assert.True(redove[0].Bytes > 0);
        Assert.Equal(304, redove[1].StatusCode);
        Assert.Equal(0, redove[1].Bytes);
    }

    // --- Паралелност и графикът -----------------------------------------------------

    [Fact]
    public async Task Paralelno_generirane_nikoga_ne_ostavya_polufayl()
    {
        var (klient, token, scena) = await ScenaAsync();

        var feed = await SazdayAsync(klient, token, new
        {
            kind = "Google",
            name = "Паралелен fd1",
            format = "Xml",
            intervalMinutes = 60,
            filters = new { categoryIds = new[] { scena.KategoriyaId } },
        });

        // Пет едновременни генерирания, всяко в свой scope (и свой DbContext).
        var zadachi = Enumerable.Range(0, 5)
            .Select(_ => _fabrika.SObhvatAsync(async dostavchik =>
            {
                var fidove = dostavchik.GetRequiredService<IFeedService>();

                var rezultat = await fidove.GenerateAsync(feed.Id);

                Assert.True(rezultat.Succeeded, rezultat.Error);
            }))
            .ToArray();

        await Task.WhenAll(zadachi);

        // Файлът на адреса е цял и валиден.
        var (xmlTekst, _) = await PublichnoAsync(klient, feed.Url);

        var xml = XDocument.Parse(xmlTekst);

        Assert.Equal(2, xml.Descendants("item").Count());
    }

    [Fact]
    public async Task Fonovata_zadacha_generira_samo_uzrelite()
    {
        var (klient, token, scena) = await ScenaAsync();

        var feed = await SazdayAsync(klient, token, new
        {
            kind = "Google",
            name = "График fd1",
            format = "Xml",
            intervalMinutes = 60,
            filters = new { categoryIds = new[] { scena.KategoriyaId } },
        });

        // Първото минаване: фидът е нов (никога не е генериран) → узрял.
        var parvoMinavane = await _fabrika.SObhvatAsync(dostavchik =>
            dostavchik.GetRequiredService<IFeedService>().GenerateDueAsync());

        Assert.True(parvoMinavane >= 1);

        var sled = await SastoyanieAsync(klient, token, feed.Id);

        Assert.NotNull(sled.LastGeneratedAt);

        // Веднага след това: интервалът не е минал → нищо ново.
        var vtoroMinavane = await _fabrika.SObhvatAsync(dostavchik =>
            dostavchik.GetRequiredService<IFeedService>().GenerateDueAsync());

        var pak = await SastoyanieAsync(klient, token, feed.Id);

        Assert.Equal(sled.LastGeneratedAt, pak.LastGeneratedAt);

        _ = vtoroMinavane;
    }

    // --- Правата, препоръката и одитът ------------------------------------------------

    [Fact]
    public async Task Redaktorat_ne_mozhe_da_pravi_fidove_a_preporakata_se_vrashta()
    {
        var (klient, token, scena) = await ScenaAsync();

        // Препоръчаният интервал идва със записа.
        var feed = await SazdayAsync(klient, token, new
        {
            kind = "Google",
            name = "Препоръка fd1",
            format = "Xml",
            intervalMinutes = 30,
            filters = new { categoryIds = new[] { scena.KategoriyaId } },
        });

        Assert.True(feed.RecommendedIntervalMinutes >= 30);

        // Без нито едно теглене „последно теглене“ е null, не 01.01.0001
        // (хванато на живо: GetValueOrDefault за структура връща default).
        using var spisak = await klient.SendAsync(TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get, "/api/feeds", accessToken: token));

        var redove = await spisak.Content.ReadFromJsonAsync<FeedTyalo[]>();

        Assert.Null(redove!.Single(red => red.Id == feed.Id).LastFetchAt);

        var redaktor = await klient.VlezAsync(PeroApiFactory.RedaktorImeyl);

        using var otkaz = await klient.SendAsync(TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post,
            "/api/feeds",
            new { kind = "Google", name = "X", format = "Xml", intervalMinutes = 60 },
            redaktor.AccessToken));

        Assert.Equal(HttpStatusCode.Forbidden, otkaz.StatusCode);
    }

    [Fact]
    public async Task Rachnoto_generirane_pishe_red_v_odita()
    {
        var (klient, token, scena) = await ScenaAsync();

        var feed = await SazdayAsync(klient, token, new
        {
            kind = "Google",
            name = "Одит fd1",
            format = "Xml",
            intervalMinutes = 60,
            filters = new { categoryIds = new[] { scena.KategoriyaId } },
        });

        await GenerirayAsync(klient, token, feed.Id);

        var red = await _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();

            return await baza.AuditLogs
                .AsNoTracking()
                .Where(zapis => zapis.Action == AuditActions.FeedGenerated
                    && zapis.EntityId == feed.Id.ToString())
                .FirstOrDefaultAsync();
        });

        Assert.NotNull(red);
    }

    [Fact]
    public async Task Nepoznatiyat_interval_se_otkazva()
    {
        var (klient, token, _) = await ScenaAsync();

        using var otgovor = await klient.SendAsync(TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post,
            "/api/feeds",
            new { kind = "Google", name = "Лош интервал", format = "Xml", intervalMinutes = 17 },
            token));

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
    }

    // --- Помощници ---------------------------------------------------------------------

    private sealed record FeedTyalo(
        Guid Id,
        string Kind,
        string Name,
        string Format,
        string Url,
        int IntervalMinutes,
        int RecommendedIntervalMinutes,
        string? IntervalWarning,
        string[] Columns,
        bool IsActive,
        DateTimeOffset? LastGeneratedAt,
        int LastProductCount,
        int LastSkippedCount,
        string? LastError,
        DateTimeOffset? LastFetchAt);

    private sealed record GenerirenTyalo(int Products, int Skipped, long DurationMs);

    private async Task<(HttpClient Klient, string Token, Scena Scena)> ScenaAsync()
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.AdminImeyl);

        if (_scena is not null)
        {
            return (klient, sesiya.AccessToken, _scena);
        }

        await Vrata.WaitAsync();

        try
        {
            _scena ??= await _fabrika.SObhvatAsync(async dostavchik =>
            {
                var baza = dostavchik.GetRequiredService<PeroDbContext>();

                return await Postroi(baza);
            });

            return (klient, sesiya.AccessToken, _scena);
        }
        finally
        {
            Vrata.Release();
        }
    }

    /// <summary>
    /// Сцената: продукт със снимка и два варианта (единият изчерпан), продукт
    /// БЕЗ снимка (пропуска се от маркетинговия фид) и чернова (не влиза).
    /// </summary>
    private static async Task<Scena> Postroi(PeroDbContext baza)
    {
        var kategoriya = new Category
        {
            Id = Guid.CreateVersion7(),
            Name = "Фидове fd1",
            Slug = $"{Prefiks}-kategoriya",
            IsActive = true,
            ShowInMenu = true,
        };

        kategoriya.Path = CategoryTree.BuildPath(null, kategoriya.Id);
        kategoriya.Depth = CategoryTree.DepthOf(kategoriya.Path);
        baza.Categories.Add(kategoriya);

        var marka = new Brand
        {
            Id = Guid.CreateVersion7(),
            Name = "Марка fd1",
            Slug = $"{Prefiks}-marka",
            IsActive = true,
        };

        baza.Brands.Add(marka);

        var cvyat = new ProductAttribute
        {
            Id = Guid.CreateVersion7(),
            Name = "Цвят fd1",
            Slug = $"{Prefiks}-cvyat",
            InputKind = AttributeInputKind.Select,
            IsVariantAxis = true,
            IsFilterable = true,
            HelpText = "Цветът.",
            IsActive = true,
        };

        baza.Attributes.Add(cvyat);

        var cheren = NovaStoynost(baza, cvyat, "Черен", $"{Prefiks}-cheren", 0);
        var sin = NovaStoynost(baza, cvyat, "Син", $"{Prefiks}-sin", 1);

        // --- Продуктът със снимка и два варианта ----------------------------
        var sNimka = NovProdukt(baza, kategoriya, marka, "Писалка fd1", $"{Prefiks}-pisalka");

        baza.ProductImages.Add(new ProductImage
        {
            Id = Guid.CreateVersion7(),
            ProductId = sNimka.Id,
            MediaAssetId = Guid.CreateVersion7(),
            SortOrder = 0,
            Role = ProductImageRole.Main,
        });

        NovVariant(baza, sNimka, $"{Prefiks.ToUpperInvariant()}-CH", 110m, 3, (cvyat, cheren));
        NovVariant(baza, sNimka, $"{Prefiks.ToUpperInvariant()}-SI", 120m, 0, (cvyat, sin));

        // --- Продуктът без снимка --------------------------------------------
        var bezSnimka = NovProdukt(baza, kategoriya, marka, "Без снимка fd1", $"{Prefiks}-bez-snimka");

        NovVariant(baza, bezSnimka, $"{Prefiks.ToUpperInvariant()}-BEZ", 50m, 5);

        // --- Черновата: не влиза никъде ---------------------------------------
        var chernova = NovProdukt(
            baza, kategoriya, marka, "Чернова fd1", $"{Prefiks}-chernova", ProductStatus.Draft);

        NovVariant(baza, chernova, $"{Prefiks.ToUpperInvariant()}-CN", 10m, 1);

        await baza.SaveChangesAsync();

        return new Scena(
            kategoriya.Id,
            sNimka.Number,
            $"{Prefiks.ToUpperInvariant()}-CH",
            $"{Prefiks.ToUpperInvariant()}-SI",
            $"{Prefiks.ToUpperInvariant()}-BEZ");
    }

    private static AttributeValue NovaStoynost(
        PeroDbContext baza,
        ProductAttribute atribut,
        string ime,
        string slug,
        int podredba)
    {
        var stoynost = new AttributeValue
        {
            Id = Guid.CreateVersion7(),
            AttributeId = atribut.Id,
            Name = ime,
            Slug = slug,
            SortOrder = podredba,
            IsActive = true,
        };

        baza.AttributeValues.Add(stoynost);

        return stoynost;
    }

    private static Product NovProdukt(
        PeroDbContext baza,
        Category kategoriya,
        Brand marka,
        string ime,
        string slug,
        ProductStatus status = ProductStatus.Published)
    {
        var produkt = new Product
        {
            Id = Guid.CreateVersion7(),
            Name = ime,
            Slug = slug,
            Kind = ProductKind.Instrument,
            Status = status,
            CategoryId = kategoriya.Id,
            BrandId = marka.Id,
            Description = $"<p>Описание на {ime}.</p>",
            ManufacturerName = "Производител fd1",
            ManufacturerAddress = "гр. София",
            PublishedAt = status == ProductStatus.Published
                ? new DateTimeOffset(2026, 5, 1, 10, 0, 0, TimeSpan.Zero)
                : null,
        };

        produkt.SetShortDescription($"Кратко за {ime}.");

        baza.Products.Add(produkt);

        baza.ProductCategories.Add(new ProductCategory
        {
            ProductId = produkt.Id,
            CategoryId = kategoriya.Id,
        });

        baza.ProductBrands.Add(new ProductBrand
        {
            ProductId = produkt.Id,
            BrandId = marka.Id,
        });

        return produkt;
    }

    private static void NovVariant(
        PeroDbContext baza,
        Product produkt,
        string sku,
        decimal cena,
        int nalichnost,
        params (ProductAttribute Os, AttributeValue Stoynost)[] osi)
    {
        var variant = new ProductVariant
        {
            Id = Guid.CreateVersion7(),
            ProductId = produkt.Id,
            Sku = sku,
            Price = cena,
            Stock = nalichnost,
            IsActive = true,
            AxisKey = osi.Length == 0
                ? string.Empty
                : VariantAxisKey.Build(osi.Select(red => (red.Os.Id, red.Stoynost.Id)).ToList()),
        };

        baza.ProductVariants.Add(variant);

        foreach (var (os, stoynost) in osi)
        {
            baza.ProductVariantValues.Add(new ProductVariantValue
            {
                ProductVariantId = variant.Id,
                AttributeId = os.Id,
                AttributeValueId = stoynost.Id,
            });
        }
    }

    private static async Task<FeedTyalo> SazdayAsync(HttpClient klient, string token, object tyalo)
    {
        using var otgovor = await klient.SendAsync(TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post, "/api/feeds", tyalo, token));

        Assert.Equal(HttpStatusCode.Created, otgovor.StatusCode);

        var feed = (await otgovor.Content.ReadFromJsonAsync<FeedTyalo>())!;

        // Ключът е дълъг, URL-безопасен и в адреса.
        Assert.True(FeedToken.IzglezhdaValiden(new Uri(feed.Url).Segments[^1]));

        return feed;
    }

    private static async Task<GenerirenTyalo> GenerirayAsync(
        HttpClient klient,
        string token,
        Guid feedId)
    {
        using var otgovor = await klient.SendAsync(TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post, $"/api/feeds/{feedId}/generate", new { }, token));

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        return (await otgovor.Content.ReadFromJsonAsync<GenerirenTyalo>())!;
    }

    private static async Task<FeedTyalo> SastoyanieAsync(HttpClient klient, string token, Guid feedId)
    {
        using var otgovor = await klient.SendAsync(TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get, $"/api/feeds/{feedId}", accessToken: token));

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        return (await otgovor.Content.ReadFromJsonAsync<FeedTyalo>())!;
    }

    /// <summary>Публичното теглене — без токен за достъп, само ключът в адреса.</summary>
    private static async Task<(string Tekst, HttpResponseMessage Otgovor)> PublichnoAsync(
        HttpClient klient,
        string url)
    {
        var otgovor = await klient.GetAsync(new Uri(url).PathAndQuery);

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        return (await otgovor.Content.ReadAsStringAsync(), otgovor);
    }
}
