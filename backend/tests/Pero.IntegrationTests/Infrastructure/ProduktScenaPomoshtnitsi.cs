using Pero.Domain.Catalog;
using Pero.Infrastructure.Persistence;

namespace Pero.IntegrationTests.Infrastructure;

/// <summary>
/// Помощниците на <see cref="ProduktScena"/>. Отделен файл, за да остане
/// самата сцена четима: в нея се вижда КАКВО има в магазина, тук — как се
/// записва.
/// </summary>
public static partial class ProduktScenata
{
    private static ProductAttribute Atribut(
        PeroDbContext baza,
        string ime,
        string slug,
        AttributeInputKind vid,
        bool os,
        int podredba,
        AttributeGroup? grupa)
    {
        var atribut = new ProductAttribute
        {
            Id = Guid.CreateVersion7(),
            Name = ime,
            Slug = slug,
            InputKind = vid,
            IsVariantAxis = os,
            IsFilterable = vid != AttributeInputKind.Number,

            // Помощният текст е задължителен за ос и за филтър (Р31) — и
            // точно той е секция 11 „помощ при избора“ на страницата.
            HelpText = $"Какво значи „{ime}“.",
            AttributeGroupId = grupa?.Id,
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
        string? hex,
        int podredba)
    {
        var stoynost = new AttributeValue
        {
            Id = Guid.CreateVersion7(),
            AttributeId = atribut.Id,
            Name = ime,
            Slug = slug,
            SwatchHex = hex,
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
        ProductSeries? seriya,
        string ime,
        string slug,
        ProductKind tip,
        int dni,
        ProductStatus sastoyanie = ProductStatus.Published)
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
            ProductSeriesId = seriya?.Id,
            Description = $"<p>Описание на {ime}.</p>",
            ManufacturerName = "Производител k8",
            ManufacturerAddress = "гр. София, ул. Първа 1",
            EuResponsibleName = "Отговорно лице k8",
            EuResponsibleAddress = "гр. София, ул. Втора 2",
            PublishedAt = sastoyanie == ProductStatus.Draft
                ? null
                : new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero).AddDays(dni),
        };

        produkt.SetShortDescription($"Кратко описание на {ime}.");

        baza.Products.Add(produkt);

        // Връзките (Р229): продукт без ред в тях чупи инварианта „основната е
        // сред връзките“, а каталогът чете именно връзките.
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

    /// <summary>
    /// Вариант с произволен брой оси. Списъкът е подреден, защото
    /// <see cref="VariantAxisKey"/> иска подредени двойки — инак два варианта
    /// с едно и също съчетание биха получили различен подпис.
    /// </summary>
    private static ProductVariant Variant(
        PeroDbContext baza,
        Product produkt,
        decimal cena,
        int nalichnost,
        string sku,
        IReadOnlyList<(ProductAttribute Os, AttributeValue Stoynost)> osi)
    {
        var variant = new ProductVariant
        {
            Id = Guid.CreateVersion7(),
            ProductId = produkt.Id,
            Sku = sku,
            Price = cena,
            Stock = nalichnost,
            LowStockThreshold = 3,
            IsActive = true,
            AxisKey = osi.Count == 0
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

    /// <summary>
    /// Ред в историята на цените. `dni` е НАЗАД от сега — правилото за 30 дни
    /// гледа назад от днес, значи и сцената трябва да е спрямо днес, а не
    /// спрямо фиксирана дата.
    /// </summary>
    private static void Istoriya(
        PeroDbContext baza,
        ProductVariant variant,
        decimal cena,
        int dni) =>
        baza.ProductPriceHistory.Add(new ProductPriceHistory
        {
            Id = Guid.CreateVersion7(),
            ProductVariantId = variant.Id,
            Price = cena,
            ChangedAt = DateTimeOffset.UtcNow.AddDays(-dni),
        });

    private static void Snimka(
        PeroDbContext baza,
        Product produkt,
        int podredba,
        ProductImageRole? rolya,
        string alt) =>
        baza.ProductImages.Add(new ProductImage
        {
            Id = Guid.CreateVersion7(),
            ProductId = produkt.Id,
            MediaAssetId = Guid.CreateVersion7(),
            SortOrder = podredba,
            Role = rolya,
            AltText = alt,
        });

    private static void Svoystvo(
        PeroDbContext baza,
        Product produkt,
        ProductAttribute atribut,
        AttributeValue stoynost,
        bool akcent) =>
        baza.ProductAttributeValues.Add(new ProductAttributeValue
        {
            Id = Guid.CreateVersion7(),
            ProductId = produkt.Id,
            AttributeId = atribut.Id,
            AttributeValueId = stoynost.Id,
            IsHighlight = akcent,
        });

    private static void SurovoSvoystvo(
        PeroDbContext baza,
        Product produkt,
        ProductAttribute atribut,
        string stoynost,
        bool akcent) =>
        baza.ProductAttributeValues.Add(new ProductAttributeValue
        {
            Id = Guid.CreateVersion7(),
            ProductId = produkt.Id,
            AttributeId = atribut.Id,
            RawValue = stoynost,
            IsHighlight = akcent,
        });
}
