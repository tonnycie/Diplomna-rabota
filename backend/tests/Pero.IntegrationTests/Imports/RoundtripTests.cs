using System.Net;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pero.Domain.Catalog;
using Pero.Domain.Common;
using Pero.Domain.Imports;
using Pero.Infrastructure.Persistence;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests.Imports;

/// <summary>
/// Кръговият тест (критерий 4): наш експорт → импорт → нов експорт =
/// еквивалентни данни, нищо изгубено.
///
/// „Празната база“ в споделената тестова база е отделно категорийно дърво:
/// експортираното от rt1 се преименува на rt9 (имена, адреси, SKU), внася се
/// като нови продукти и се изнася отново от rt9 дървото. Двата файла се
/// сравняват ред по ред и колона по колона — без колоните, които по правило
/// се различават: номерата и системните ид-та (нови са), статусът (импортът
/// никога не публикува) и „Родителски“ (носи новия номер).
/// </summary>
[Collection(ApiCollection.Ime)]
public class RoundtripTests
{
    private const string Prefiks = "rt1";

    // „Публикувано (WC)“ носи статуса, а импортът никога не публикува —
    // затова е при изключените наред със статусните колони.
    private static readonly string[] IzklyucheniKoloni =
    [
        "№", "Системно ID", "Системно ID на варианта", "Статус", "Публикуван на",
        "Публикувано (WC)", "Родителски",
    ];

    private readonly PeroApiFactory _fabrika;

    public RoundtripTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    [Fact]
    public async Task Eksport_import_eksport_dava_ekvivalentni_danni()
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.AdminImeyl);
        var token = sesiya.AccessToken;

        var koren = await PostroiScenaAsync();

        // 1. Експорт на rt1 дървото — нашият формат, машинен CSV, с метата.
        var faylA = await EksportAsync(klient, token, koren);

        // 2. Преименуване: rt1 → rt9 прави всички идентичности нови. Номерата
        //    се отместват към несъществуващи, НО последователно и в „№“, и в
        //    „Родителски“ — връзката вариация → родител е по номера от файла.
        var faylB = Prenomeriran(faylA
            .Replace("rt1", "rt9", StringComparison.Ordinal)
            .Replace("RT1", "RT9", StringComparison.Ordinal));

        // 3. Импорт на преименувания файл: всичко е ново.
        var kachen = await ImportTests.KachiAsync(
            klient, token, Encoding.UTF8.GetBytes(faylB), "roundtrip.csv");

        Assert.Equal("Nash", kachen.Source);

        // „Празната база“: системните ид-та се изключват от съпоставянето —
        // те са самоличността на СТАРИТЕ продукти, а тук всичко трябва да е
        // ново. Номерът остава: по него вариацията намира родителя си във
        // файла, а стойностите му вече са отместени към несъществуващи.
        var mapvane = new
        {
            currency = (string?)null,
            mapping = kachen.Columns
                .Select(kolona => new
                {
                    index = kolona.Index,
                    field = kolona.SuggestedField is "product_id" or "variant_id"
                        ? null
                        : kolona.SuggestedField,
                })
                .ToArray(),
        };

        await ImportTests.StartirayAsync(klient, token, kachen.RunId, mapvane);

        await _fabrika.SObhvatAsync(async dostavchik =>
        {
            await dostavchik
                .GetRequiredService<Pero.Application.Imports.ImportRunner>()
                .RunAsync(kachen.RunId);
        });

        var sastoyanie = await ImportTests.SastoyanieAsync(klient, token, kachen.RunId);

        Assert.Equal("Done", sastoyanie.Status);
        Assert.Equal(2, sastoyanie.Created);
        Assert.Equal(0, sastoyanie.Errors);

        // 4. Експорт на новото rt9 дърво.
        var korenRt9 = await _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();

            return await baza.Categories
                .AsNoTracking()
                .Where(red => red.Name == "Пишещи rt9")
                .Select(red => red.Id)
                .FirstAsync();
        });

        var faylB2 = await EksportAsync(klient, token, korenRt9);

        // 5. Сравнението: нормализираме rt9 → rt1 и броим всяка клетка.
        var normalizirano = faylB2
            .Replace("rt9", "rt1", StringComparison.Ordinal)
            .Replace("RT9", "RT1", StringComparison.Ordinal);

        var tablicaA = CsvReader.Parse(faylA);
        var tablicaB = CsvReader.Parse(normalizirano);

        Assert.Equal(tablicaA.Headers, tablicaB.Headers);
        Assert.Equal(tablicaA.Rows.Count, tablicaB.Rows.Count);

        var redoveA = PoKlyuch(tablicaA);
        var redoveB = PoKlyuch(tablicaB);

        Assert.Equal(redoveA.Keys.Order(), redoveB.Keys.Order());

        foreach (var (klyuch, redA) in redoveA)
        {
            var redB = redoveB[klyuch];

            for (var i = 0; i < tablicaA.Headers.Count; i++)
            {
                if (IzklyucheniKoloni.Contains(tablicaA.Headers[i], StringComparer.Ordinal))
                {
                    continue;
                }

                Assert.True(
                    redA[i] == redB[i],
                    $"Ред „{klyuch}“, колона „{tablicaA.Headers[i]}“: "
                    + $"изнесено „{redA[i]}“, върнало се „{redB[i]}“.");
            }
        }
    }

    /// <summary>„№“ и „Родителски“ с отместени номера — никой не съществува в базата.</summary>
    private static string Prenomeriran(string csv)
    {
        const int otmestvane = 900000;

        var tablica = CsvReader.Parse(csv);
        var zaglavki = tablica.Headers.ToList();
        var nomer = zaglavki.IndexOf("№");
        var roditelski = zaglavki.IndexOf("Родителски");

        var redove = tablica.Rows
            .Select(red =>
            {
                var poleta = red.Fields.ToArray();

                if (nomer >= 0 && int.TryParse(poleta[nomer], out var n))
                {
                    poleta[nomer] = (n + otmestvane).ToString();
                }

                if (roditelski >= 0
                    && poleta[roditelski].StartsWith("id:", StringComparison.Ordinal)
                    && int.TryParse(poleta[roditelski][3..], out var r))
                {
                    poleta[roditelski] = "id:" + (r + otmestvane);
                }

                return (IReadOnlyList<string>)poleta;
            })
            .ToList();

        return Pero.Domain.Reports.CsvDialect.Mashinen.Sglobi(tablica.Headers, redove);
    }

    /// <summary>Редовете по ключ: SKU-то, а редът-родител (без SKU) — името.</summary>
    private static Dictionary<string, IReadOnlyList<string>> PoKlyuch(CsvTable tablica)
    {
        var kod = tablica.Headers.ToList().IndexOf("Код");
        var ime = tablica.Headers.ToList().IndexOf("Име");

        return tablica.Rows.ToDictionary(
            red => red.Fields[kod].Length > 0 ? red.Fields[kod] : "roditel:" + red.Fields[ime],
            red => red.Fields,
            StringComparer.Ordinal);
    }

    private static async Task<string> EksportAsync(HttpClient klient, string token, Guid kategoriya)
    {
        using var otgovor = await klient.SendAsync(TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post,
            "/api/products/export",
            new
            {
                template = "Nash",
                format = "StandardCsv",
                includeMeta = true,
                filters = new { categoryIds = new[] { kategoriya } },
            },
            token));

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        return await otgovor.Content.ReadAsStringAsync();
    }

    /// <summary>Дървото rt1: пълен прост продукт и продукт с две вариации.</summary>
    private Task<Guid> PostroiScenaAsync() =>
        _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();

            var ima = await baza.Categories
                .AsNoTracking()
                .Where(red => red.Name == "Пишещи rt1")
                .Select(red => (Guid?)red.Id)
                .FirstOrDefaultAsync();

            if (ima is { } gotova)
            {
                return gotova;
            }

            var koren = new Category
            {
                Id = Guid.CreateVersion7(),
                Name = "Пишещи rt1",
                Slug = $"{Prefiks}-pishteshti",
                IsActive = true,
                ShowInMenu = true,
            };

            koren.Path = CategoryTree.BuildPath(null, koren.Id);
            koren.Depth = CategoryTree.DepthOf(koren.Path);
            baza.Categories.Add(koren);

            var pisalki = new Category
            {
                Id = Guid.CreateVersion7(),
                ParentId = koren.Id,
                Name = "Писалки rt1",
                Slug = $"{Prefiks}-pisalki",
                IsActive = true,
                ShowInMenu = true,
            };

            pisalki.Path = CategoryTree.BuildPath(koren.Path, pisalki.Id);
            pisalki.Depth = CategoryTree.DepthOf(pisalki.Path);
            baza.Categories.Add(pisalki);

            var marka = new Brand
            {
                Id = Guid.CreateVersion7(),
                Name = "Марка rt1",
                Slug = $"{Prefiks}-marka",
                IsActive = true,
            };

            baza.Brands.Add(marka);

            var seriya = new ProductSeries
            {
                Id = Guid.CreateVersion7(),
                BrandId = marka.Id,
                Name = "Серия rt1",
                Slug = $"{Prefiks}-seriya",
                IsActive = true,
            };

            baza.ProductSeries.Add(seriya);

            var tag = new Tag
            {
                Id = Guid.CreateVersion7(),
                Kind = TagKind.Occasion,
                Name = "Повод rt1",
                Slug = $"{Prefiks}-povod",
                IsActive = true,
            };

            baza.Tags.Add(tag);

            var cvyat = new ProductAttribute
            {
                Id = Guid.CreateVersion7(),
                Name = "Цвят rt1",
                Slug = $"{Prefiks}-cvyat",
                InputKind = AttributeInputKind.Select,
                IsVariantAxis = true,
                IsFilterable = true,
                HelpText = "Цветът.",
                IsActive = true,
            };

            baza.Attributes.Add(cvyat);

            var cheren = Stoynost(baza, cvyat, "Черен", $"{Prefiks}-cheren", 0);
            var sin = Stoynost(baza, cvyat, "Син", $"{Prefiks}-sin", 1);

            var material = new ProductAttribute
            {
                Id = Guid.CreateVersion7(),
                Name = "Материал rt1",
                Slug = $"{Prefiks}-material",
                InputKind = AttributeInputKind.Select,
                IsFilterable = true,
                HelpText = "Материалът.",
                IsActive = true,
            };

            baza.Attributes.Add(material);

            var mesing = Stoynost(baza, material, "Месинг", $"{Prefiks}-mesing", 0);

            // --- Пълният прост продукт --------------------------------------
            var palen = Produkt(baza, pisalki, marka, "Пълен rt1", $"{Prefiks}-palen");

            palen.ProductSeriesId = seriya.Id;
            palen.MetaTitle = "SEO rt1";
            palen.MetaDescription = "SEO описание rt1";
            palen.EngravingAllowed = true;
            palen.EngravingMaxChars = 20;
            palen.EngravingPrice = 12m;
            palen.EngravingExtraDays = 2;
            palen.SafetyWarnings = "Не е играчка rt1.";

            baza.ProductTags.Add(new ProductTag { ProductId = palen.Id, TagId = tag.Id });

            var palenVariant = Variant(baza, palen, "RT1-P-1", 100m, 5);

            palenVariant.SalePrice = 80m;
            palenVariant.SaleStartsAt = ShopTime.StartOfDay(new DateOnly(2026, 6, 1));
            palenVariant.SaleEndsAt = ShopTime.EndOfDay(new DateOnly(2026, 6, 30));
            palenVariant.Mpn = "MP-RT1";
            palenVariant.WeightGrams = 15;
            palenVariant.LengthCm = 14.2m;
            palenVariant.PackSize = 1;

            baza.ProductAttributeValues.Add(new ProductAttributeValue
            {
                Id = Guid.CreateVersion7(),
                ProductId = palen.Id,
                AttributeId = material.Id,
                AttributeValueId = mesing.Id,
            });

            // --- Вариантният -------------------------------------------------
            var varianten = Produkt(baza, pisalki, marka, "Вариантен rt1", $"{Prefiks}-varianten");

            var varCheren = Variant(baza, varianten, "RT1-V-CH", 110m, 3, (cvyat, cheren));
            var varSin = Variant(baza, varianten, "RT1-V-SI", 120m, 0, (cvyat, sin));

            varCheren.SortOrder = 0;
            varSin.SortOrder = 1;

            baza.ProductLinks.Add(new ProductLink
            {
                ProductId = palen.Id,
                LinkedProductId = varianten.Id,
                Kind = ProductLinkKind.Upsell,
                SortOrder = 0,
            });

            await baza.SaveChangesAsync();

            return koren.Id;
        });

    private static AttributeValue Stoynost(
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

    private static Product Produkt(
        PeroDbContext baza,
        Category kategoriya,
        Brand marka,
        string ime,
        string slug)
    {
        var produkt = new Product
        {
            Id = Guid.CreateVersion7(),
            Name = ime,
            Slug = slug,
            Kind = ProductKind.Instrument,
            Status = ProductStatus.Published,
            CategoryId = kategoriya.Id,
            BrandId = marka.Id,
            Description = $"<p>Описание на {ime}.</p>",
            ManufacturerName = "Производител rt1",
            ManufacturerAddress = "гр. София, ул. Първа 1",
            PublishedAt = new DateTimeOffset(2026, 5, 1, 10, 0, 0, TimeSpan.Zero),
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

    private static ProductVariant Variant(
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

        return variant;
    }
}
