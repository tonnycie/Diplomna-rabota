using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Pero.Infrastructure.Persistence;

namespace Pero.IntegrationTests;

/// <summary>
/// Самата миграция M0023 (Р212, Р214): старите редове са непокътнати, а базата сама
/// пази онова, което услугите обещават. Със своя база, по същата причина като при
/// M0021.
/// </summary>
public class MigrationM0023Tests
{
    private const string Predi = "M0022_SingleVariant";
    private const string Tazi = "M0023_ShippingAndLinks";

    private static readonly Guid A = Guid.NewGuid();
    private static readonly Guid B = Guid.NewGuid();
    private static readonly Guid C = Guid.NewGuid();

    [Fact]
    public async Task Starite_redove_ostavat_a_vrazkite_se_pazyat_ot_bazata()
    {
        await using var baza = MigrationM0021Tests.NovaBaza("PeroDb_Test_M0023");

        await baza.Database.EnsureDeletedAsync();

        try
        {
            var migrator = baza.GetService<IMigrator>();

            await migrator.MigrateAsync(Predi);
            await baza.Database.ExecuteSqlRawAsync(StariRedove());

            var predi = await ChisloAsync(baza, HeshNaVariantite);

            await migrator.MigrateAsync(Tazi);

            Assert.Equal(predi, await ChisloAsync(baza, HeshNaVariantite));
            Assert.Equal(3, await ChisloAsync(baza,
                "SELECT COUNT(*) FROM ProductVariants WHERE WeightGrams IS NULL AND LengthCm IS NULL AND WidthCm IS NULL AND HeightCm IS NULL"));
            Assert.Equal(0, await ChisloAsync(baza, VsichkiVrazki));

            await RazmeriteAsync(baza);
            await VrazkiteAsync(baza);

            await migrator.MigrateAsync(Predi);

            Assert.Equal(0, await ChisloAsync(baza,
                "SELECT COUNT(*) FROM sys.tables WHERE name = 'ProductLinks'"));
            Assert.Equal(0, await ChisloAsync(baza,
                "SELECT COUNT(*) FROM sys.columns WHERE name IN ('WeightGrams', 'LengthCm', 'WidthCm', 'HeightCm')"));

            // Назад и пак напред е истинският път след грешка.
            await migrator.MigrateAsync(Tazi);

            Assert.Equal(0, await ChisloAsync(baza, VsichkiVrazki));
        }
        finally
        {
            await baza.Database.EnsureDeletedAsync();
        }
    }

    /// <summary>Нулата и отрицателното не минават и покрай услугата; празното минава.</summary>
    private static async Task RazmeriteAsync(PeroDbContext baza)
    {
        await OtkazvaAsync(baza, "UPDATE ProductVariants SET WeightGrams = 0", "CK_ProductVariants_WeightGrams");
        await OtkazvaAsync(baza, "UPDATE ProductVariants SET LengthCm = 0", "CK_ProductVariants_Razmeri");
        await OtkazvaAsync(baza, "UPDATE ProductVariants SET WidthCm = -1", "CK_ProductVariants_Razmeri");
        await OtkazvaAsync(baza, "UPDATE ProductVariants SET HeightCm = 0", "CK_ProductVariants_Razmeri");

        await baza.Database.ExecuteSqlRawAsync(
            "UPDATE ProductVariants SET WeightGrams = 27, LengthCm = 16.5, HeightCm = 999.9");

        Assert.Equal(3, await ChisloAsync(baza,
            "SELECT COUNT(*) FROM ProductVariants WHERE LengthCm = 16.5 AND WidthCm IS NULL AND HeightCm = 999.9"));
    }

    private static async Task VrazkiteAsync(PeroDbContext baza)
    {
        await IzpalniAsync(
            baza,
            Vrazka(A, B, "Upsell") + Vrazka(A, B, "Complement") + Vrazka(C, A, "Upsell"));

        // В двата списъка може, два пъти в един не може.
        await OtkazvaAsync(baza, Vrazka(A, B, "Upsell"), "PK_ProductLinks");

        // Към продукт, който го няма, също.
        await OtkazvaAsync(
            baza, Vrazka(A, Guid.NewGuid(), "Upsell"), "FK_ProductLinks_Products_LinkedProductId");

        // Продукт, който някой предлага, не изчезва под връзката: базата отказва,
        // докато `DeleteAsync` не махне реда изрично.
        await OtkazvaAsync(
            baza,
            $"DELETE FROM Products WHERE Id = '{A}'",
            "FK_ProductLinks_Products_LinkedProductId");

        await IzpalniAsync(
            baza,
            $"DELETE FROM ProductLinks WHERE LinkedProductId = '{A}'; DELETE FROM Products WHERE Id = '{A}'");

        // Неговите си връзки ги отнася каскадата.
        Assert.Equal(0, await ChisloAsync(baza, VsichkiVrazki));
        Assert.Equal(2, await ChisloAsync(baza, "SELECT COUNT(*) FROM Products"));
    }

    private const string VsichkiVrazki = "SELECT COUNT(*) FROM ProductLinks";

    private const string HeshNaVariantite =
        "SELECT CHECKSUM_AGG(CHECKSUM(Id, ProductId, Sku, AxisKey, Price, Stock, IsActive, SortOrder, CreatedAt)) FROM ProductVariants";

    private static string Vrazka(Guid ot, Guid kam, string vid) =>
        $"INSERT INTO ProductLinks (ProductId, LinkedProductId, Kind, SortOrder) VALUES ('{ot}', '{kam}', '{vid}', 0);";

    private static string StariRedove()
    {
        var kategoriya = Guid.NewGuid();
        var marka = Guid.NewGuid();

        string Produkt(Guid id, string ime) => $"""
            INSERT INTO Products (Id, Name, Slug, Kind, Status, CategoryId, BrandId, ShortDescription, ShortDescriptionText, Description, ManufacturerName, ManufacturerAddress, EngravingAllowed, SortOrder, CreatedAt)
            VALUES ('{id}', N'{ime}', 'm23-{ime}', 'Instrument', 'Draft', '{kategoriya}', '{marka}', '', '', '', '', '', 0, 0, SYSDATETIMEOFFSET());
            INSERT INTO ProductVariants (Id, ProductId, Sku, AxisKey, Price, Stock, IsActive, SortOrder, CreatedAt)
            VALUES (NEWID(), '{id}', '{ime}', '', 10, 4, 1, 0, '2026-10-01T08:00:00+00:00');
            """;

        return $"""
            INSERT INTO Categories (Id, Path, Depth, Name, Slug, SortOrder, IsActive, ShowInMenu, CreatedAt)
            VALUES ('{kategoriya}', '/m23/', 0, N'М23', 'm23', 0, 1, 0, SYSDATETIMEOFFSET());
            INSERT INTO Brands (Id, Name, Slug, SortOrder, IsActive, CreatedAt)
            VALUES ('{marka}', N'М23', 'm23', 0, 1, SYSDATETIMEOFFSET());
            {Produkt(A, "A")}
            {Produkt(B, "B")}
            {Produkt(C, "C")}
            """;
    }

    private static Task IzpalniAsync(PeroDbContext baza, string zayavka) =>
        baza.Database.ExecuteSqlRawAsync(zayavka);

    private static async Task OtkazvaAsync(PeroDbContext baza, string zayavka, string pravilo)
    {
        var greshka = await Assert.ThrowsAsync<SqlException>(
            () => IzpalniAsync(baza, zayavka));

        Assert.Contains(pravilo, greshka.Message, StringComparison.Ordinal);
    }

    private static async Task<int> ChisloAsync(PeroDbContext baza, string zayavka)
    {
        await baza.Database.OpenConnectionAsync();
        await using var komanda = baza.Database.GetDbConnection().CreateCommand();
        komanda.CommandText = zayavka;

        return Convert.ToInt32(
            await komanda.ExecuteScalarAsync(),
            System.Globalization.CultureInfo.InvariantCulture);
    }
}
