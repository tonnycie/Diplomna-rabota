using Microsoft.Extensions.DependencyInjection;
using Pero.Domain.Catalog;
using Pero.Infrastructure.Persistence;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests.Exports;

/// <summary>
/// Сцената на експортните тестове (представка „ei1“). Строи се направо в
/// базата, като <see cref="ProduktScena"/>: предметът е ЧЕТЕНЕ — експортът
/// нищо не записва освен реда в одита.
///
/// Какво има: пълен прост продукт (GPSR, гравиране, промоция, размери, мета,
/// снимки, спецификация, връзки), продукт с два варианта по ос „Цвят“ (единият
/// изчерпан), чернова, продукт в кошчето, изчерпан консуматив и продукт със
/// специални знаци в името — точно случаите от матрицата в
/// `11-plan-za-testove.md`.
/// </summary>
public sealed record ExportScena(
    Guid KategoriyaPishteshti,
    Guid KategoriyaPisalki,
    Guid KategoriyaPodaraci,
    Guid KategoriyaPrazna,
    int PalenNomer,
    Guid PalenId,
    Guid PalenSnimkaMediaId,
    int VariantenNomer,
    string SkuPalen,
    string SkuCheren,
    string SkuSin,
    string SkuIzcherpan,
    string SkuSpecialen);

public static class ExportScenata
{
    public const string Prefiks = "ei1";

    public const string ImeSpecialen = "Спец \"кавички\"; и запетая, ei1";

    private static readonly SemaphoreSlim Vrata = new(1, 1);
    private static ExportScena? _scena;

    public static async Task<ExportScena> Vzemi(PeroApiFactory fabrika)
    {
        if (_scena is not null)
        {
            return _scena;
        }

        await Vrata.WaitAsync();

        try
        {
            _scena ??= await fabrika.SObhvatAsync(async dostavchik =>
            {
                var baza = dostavchik.GetRequiredService<PeroDbContext>();

                return await Postroi(baza);
            });

            return _scena;
        }
        finally
        {
            Vrata.Release();
        }
    }

    private static async Task<ExportScena> Postroi(PeroDbContext baza)
    {
        // --- Дървото: Пишещи > Писалки, плюс Подаръци и една празна ---------
        var pishteshti = Kategoriya(baza, "Пишещи ei1", $"{Prefiks}-pishteshti", null);
        var pisalki = Kategoriya(baza, "Писалки ei1", $"{Prefiks}-pisalki", pishteshti);
        var podaraci = Kategoriya(baza, "Подаръци ei1", $"{Prefiks}-podaraci", null);
        var prazna = Kategoriya(baza, "Празна ei1", $"{Prefiks}-prazna", null);

        var marka = new Brand
        {
            Id = Guid.CreateVersion7(),
            Name = "Марка ei1",
            Slug = $"{Prefiks}-marka",
            IsActive = true,
        };

        baza.Brands.Add(marka);

        var seriya = new ProductSeries
        {
            Id = Guid.CreateVersion7(),
            BrandId = marka.Id,
            Name = "Серия ei1",
            Slug = $"{Prefiks}-seriya",
            IsActive = true,
        };

        baza.ProductSeries.Add(seriya);

        var tag = new Tag
        {
            Id = Guid.CreateVersion7(),
            Kind = TagKind.Occasion,
            Name = "Повод ei1",
            Slug = $"{Prefiks}-povod",
            IsActive = true,
        };

        baza.Tags.Add(tag);

        // Ос „Цвят“ с две стойности и спецификация „Материал“.
        var cvyat = Atribut(baza, "Цвят ei1", $"{Prefiks}-cvyat", os: true, 0);
        var cheren = Stoynost(baza, cvyat, "Черен", $"{Prefiks}-cheren", 0);
        var sin = Stoynost(baza, cvyat, "Син", $"{Prefiks}-sin", 1);

        var material = Atribut(baza, "Материал ei1", $"{Prefiks}-material", os: false, 1);
        var mesing = Stoynost(baza, material, "Месинг", $"{Prefiks}-mesing", 0);

        // --- 1. Пълният прост продукт ---------------------------------------
        var palen = Produkt(baza, pisalki, marka, "Пълен ei1", $"{Prefiks}-palen",
            ProductKind.Instrument, ProductStatus.Published);

        palen.ProductSeriesId = seriya.Id;
        palen.MetaTitle = "SEO заглавие ei1";
        palen.MetaDescription = "SEO описание ei1";
        palen.EngravingAllowed = true;
        palen.EngravingMaxChars = 20;
        palen.EngravingPrice = 12m;
        palen.EngravingExtraDays = 2;
        palen.SafetyWarnings = "Не е играчка ei1.";

        // Втора категория (Р229): продуктът е и подарък.
        baza.ProductCategories.Add(new ProductCategory
        {
            ProductId = palen.Id,
            CategoryId = podaraci.Id,
        });

        baza.ProductTags.Add(new ProductTag { ProductId = palen.Id, TagId = tag.Id });

        var palenVariant = Variant(baza, palen, "EI1-AT-1", 100m, 5);

        palenVariant.SalePrice = 80m;
        palenVariant.SaleStartsAt = new DateTimeOffset(2026, 6, 1, 0, 0, 0, TimeSpan.Zero);
        palenVariant.SaleEndsAt = new DateTimeOffset(2026, 6, 30, 0, 0, 0, TimeSpan.Zero);
        palenVariant.Gtin = "3800000000011";
        palenVariant.Mpn = "AT-1";
        palenVariant.WeightGrams = 15;
        palenVariant.LengthCm = 14.2m;
        palenVariant.PackSize = 1;

        var snimkaMediaId = Guid.CreateVersion7();

        baza.ProductImages.Add(new ProductImage
        {
            Id = Guid.CreateVersion7(),
            ProductId = palen.Id,
            MediaAssetId = snimkaMediaId,
            SortOrder = 1,
            Role = ProductImageRole.Main,
            AltText = "Главна ei1",
        });

        baza.ProductImages.Add(new ProductImage
        {
            Id = Guid.CreateVersion7(),
            ProductId = palen.Id,
            MediaAssetId = Guid.CreateVersion7(),
            SortOrder = 0,
            Role = null,
            AltText = "Детайл ei1",
        });

        baza.ProductAttributeValues.Add(new ProductAttributeValue
        {
            Id = Guid.CreateVersion7(),
            ProductId = palen.Id,
            AttributeId = material.Id,
            AttributeValueId = mesing.Id,
        });

        // --- 2. Вариантният: черен (наличен) и син (изчерпан) ----------------
        var varianten = Produkt(baza, pisalki, marka, "Вариантен ei1", $"{Prefiks}-varianten",
            ProductKind.Instrument, ProductStatus.Published);

        var varCheren = Variant(baza, varianten, "EI1-V-CH", 110m, 3, (cvyat, cheren));
        var varSin = Variant(baza, varianten, "EI1-V-SI", 120m, 0, (cvyat, sin));

        varCheren.SortOrder = 0;
        varSin.SortOrder = 1;

        // „По-скъпи“: пълният предлага вариантния.
        baza.ProductLinks.Add(new ProductLink
        {
            ProductId = palen.Id,
            LinkedProductId = varianten.Id,
            Kind = ProductLinkKind.Upsell,
            SortOrder = 0,
        });

        // --- 3–6. Чернова, кошче, изчерпан консуматив, специални знаци -------
        var chernova = Produkt(baza, pisalki, marka, "Чернова ei1", $"{Prefiks}-chernova",
            ProductKind.Instrument, ProductStatus.Draft);

        Variant(baza, chernova, "EI1-CN", 50m, 1);

        var koshche = Produkt(baza, pisalki, marka, "Кошче ei1", $"{Prefiks}-koshche",
            ProductKind.Instrument, ProductStatus.Trashed);

        Variant(baza, koshche, "EI1-KO", 60m, 1);

        var izcherpan = Produkt(baza, podaraci, marka, "Изчерпан ei1", $"{Prefiks}-izcherpan",
            ProductKind.Consumable, ProductStatus.Published);

        Variant(baza, izcherpan, "EI1-IZ", 6m, 0);

        var specialen = Produkt(baza, podaraci, marka, ImeSpecialen, $"{Prefiks}-specialen",
            ProductKind.Accessory, ProductStatus.Published);

        specialen.Description = "<p>Ред първи.\nРед втори ei1.</p>";

        Variant(baza, specialen, "EI1-SP", 9.90m, 2);

        await baza.SaveChangesAsync();

        return new ExportScena(
            pishteshti.Id,
            pisalki.Id,
            podaraci.Id,
            prazna.Id,
            palen.Number,
            palen.Id,
            snimkaMediaId,
            varianten.Number,
            "EI1-AT-1",
            "EI1-V-CH",
            "EI1-V-SI",
            "EI1-IZ",
            "EI1-SP");
    }

    private static Category Kategoriya(
        PeroDbContext baza,
        string ime,
        string slug,
        Category? roditel)
    {
        var kategoriya = new Category
        {
            Id = Guid.CreateVersion7(),
            ParentId = roditel?.Id,
            Name = ime,
            Slug = slug,
            IsActive = true,
            ShowInMenu = true,
        };

        kategoriya.Path = CategoryTree.BuildPath(roditel?.Path, kategoriya.Id);
        kategoriya.Depth = CategoryTree.DepthOf(kategoriya.Path);

        baza.Categories.Add(kategoriya);

        return kategoriya;
    }

    private static ProductAttribute Atribut(
        PeroDbContext baza,
        string ime,
        string slug,
        bool os,
        int podredba)
    {
        var atribut = new ProductAttribute
        {
            Id = Guid.CreateVersion7(),
            Name = ime,
            Slug = slug,
            InputKind = AttributeInputKind.Select,
            IsVariantAxis = os,
            IsFilterable = true,
            HelpText = $"Какво значи „{ime}“.",
            SortOrder = podredba,
            IsActive = true,
        };

        baza.Attributes.Add(atribut);

        return atribut;
    }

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
        string slug,
        ProductKind tip,
        ProductStatus sastoyanie)
    {
        var produkt = new Product
        {
            Id = Guid.CreateVersion7(),
            Name = ime,
            Slug = slug,
            Kind = tip,
            Status = sastoyanie,
            CategoryId = kategoriya.Id,
            BrandId = marka.Id,
            Description = $"<p>Описание на {ime}.</p>",
            ManufacturerName = "Производител ei1",
            ManufacturerAddress = "гр. София, ул. Първа 1",
            PublishedAt = sastoyanie == ProductStatus.Published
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
