using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Pero.Domain.Catalog;
using Pero.Domain.Stock;
using Pero.Infrastructure.Persistence;

namespace Pero.IntegrationTests;

/// <summary>
/// Самата миграция M0022 (Р211): кой вариант остава включен и дали останалото е
/// непокътнато. Със своя база, по същата причина като при M0021.
/// </summary>
public class MigrationM0022Tests
{
    private const string Predi = "M0021_Inventory";
    private const string Tazi = "M0022_SingleVariant";

    /// <summary>
    /// Сцената се пише и чете през днешния модел, а той знае и колоните от по-новите
    /// миграции (M0023, M0026, M0039). Тук те са само за да мине заявката; M0022 не ги гледа.
    /// </summary>
    private const string KoloniteSled =
        "ALTER TABLE ProductVariants ADD WeightGrams int NULL, LengthCm decimal(6,1) NULL, WidthCm decimal(6,1) NULL, HeightCm decimal(6,1) NULL,"
        + " ShippingClassId uniqueidentifier NULL, CostPrice decimal(18,4) NULL;"
        + "ALTER TABLE Products ADD ScheduledFor datetimeoffset NULL;"
        + "ALTER TABLE Categories ADD BottomDescription nvarchar(max) NULL, FaqTitle nvarchar(200) NULL, BannerMediaAssetId uniqueidentifier NULL, DefaultSort nvarchar(32) NULL;"
        + "ALTER TABLE Brands ADD ParentId uniqueidentifier NULL, BottomDescription nvarchar(max) NULL, FaqTitle nvarchar(200) NULL, BannerMediaAssetId uniqueidentifier NULL;";

    [Fact]
    public async Task Ostava_tochno_tozi_koyto_magazinat_pokazva()
    {
        await using var baza = MigrationM0021Tests.NovaBaza("PeroDb_Test_M0022");

        await baza.Database.EnsureDeletedAsync();

        try
        {
            var migrator = baza.GetService<IMigrator>();

            await migrator.MigrateAsync(Predi);
            await baza.Database.ExecuteSqlRawAsync(KoloniteSled);
            await SceniteAsync(baza);

            var predi = await VsichkiAsync(baza);

            // Правилото на магазина, питано преди промяната: миграцията го повтаря в
            // SQL и двете не бива да се разминат.
            var ochakvani = predi
                .GroupBy(variant => variant.ProductId)
                .Select(grupa => VariantMatrix.PoPodrazbirane(grupa.Select(variant => new VariantFact(
                    variant.Id, new Dictionary<Guid, Guid>(), variant.IsActive,
                    StockAvailability.MozheDaSeKupi(StockFacts.Of(variant))))))
                .Where(izbran => izbran is not null)
                .Select(izbran => izbran!.Value.VariantId)
                .ToHashSet();

            await migrator.MigrateAsync(Tazi);

            var sled = await VsichkiAsync(baza);

            Assert.Equal(["A1", "B2", "C2", "D2", "E1"], sled
                .Where(variant => variant.IsActive).Select(variant => variant.Sku).Order());
            Assert.Equal(ochakvani, sled
                .Where(variant => variant.IsActive).Select(variant => variant.Id).ToHashSet());

            // Нищо друго не е пипнато.
            Assert.Equal(
                predi.Select(variant => (variant.Id, variant.Sku, variant.Price, variant.Stock)),
                sled.Select(variant => (variant.Id, variant.Sku, variant.Price, variant.Stock)));

            await migrator.MigrateAsync(Predi);

            // Включват се всички освен „F“: там няма включен, до който да се върнат.
            Assert.Equal(["F1", "F2"], (await VsichkiAsync(baza))
                .Where(variant => !variant.IsActive).Select(variant => variant.Sku).Order());
        }
        finally
        {
            await baza.Database.EnsureDeletedAsync();
        }
    }

    private static Task<List<ProductVariant>> VsichkiAsync(PeroDbContext baza) =>
        baza.ProductVariants
            .AsNoTracking()
            .OrderBy(variant => variant.SortOrder)
            .ThenBy(variant => variant.Sku)
            .ThenBy(variant => variant.Id)
            .ToListAsync();

    /// <summary>
    /// A: всички налични, остава първият по номер. B: първият е изчерпан. C: първият е
    /// без следене и „Изчерпан“, вторият без следене и „В наличност“. D: ръчната
    /// подредба бие номера, а изключеният пръв не се връща. E: нищо не е налично. F:
    /// всичко е изключено и остава така.
    /// </summary>
    private static async Task SceniteAsync(PeroDbContext baza)
    {
        var kategoriya = new Category { Id = Guid.CreateVersion7(), Name = "М22", Slug = "m22", Path = "/m22/" };
        var marka = new Brand { Id = Guid.CreateVersion7(), Name = "М22", Slug = "m22" };

        baza.AddRange(kategoriya, marka);

        void Produkt(string ime, params ProductVariant[] varianti)
        {
            var produkt = new Product
            {
                Id = Guid.CreateVersion7(),
                Name = ime,
                Slug = $"m22-{ime.ToLowerInvariant()}",
                CategoryId = kategoriya.Id,
                BrandId = marka.Id,
            };

            baza.Add(produkt);

            foreach (var variant in varianti)
            {
                variant.ProductId = produkt.Id;
                variant.AxisKey = variant.Sku!;
                baza.Add(variant);
            }
        }

        static ProductVariant Variant(
            string sku,
            int stock = 0,
            int red = 0,
            bool vklyuchen = true,
            bool sledi = true,
            StockStatus status = StockStatus.OutOfStock) => new()
            {
                Id = Guid.CreateVersion7(),
                Sku = sku,
                Price = 10m,
                Stock = stock,
                SortOrder = red,
                IsActive = vklyuchen,
                TrackStock = sledi,
                StockStatus = status,
            };

        Produkt("A", Variant("A2", 5), Variant("A1", 3), Variant("A3", 9));
        Produkt("B", Variant("B1"), Variant("B2", 4), Variant("B3", 5));
        Produkt(
            "C",
            Variant("C1", 7, sledi: false),
            Variant("C2", sledi: false, status: StockStatus.InStock));
        Produkt(
            "D",
            Variant("D1", 5, red: 2),
            Variant("D2", 5, red: 1),
            Variant("D3", 5, red: 0, vklyuchen: false));
        Produkt("E", Variant("E1"), Variant("E2"));
        Produkt("F", Variant("F1", 5, vklyuchen: false), Variant("F2", 5, vklyuchen: false));

        await baza.SaveChangesAsync();
    }
}
