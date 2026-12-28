using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Pero.Application.Common.Interfaces;
using Pero.Infrastructure.Persistence;
using Pero.Infrastructure.Services;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests;

/// <summary>
/// Самата миграция M0021 върху редове отпреди нея (Р206). Има своя база: общата
/// на тестовете тръгва направо от последната миграция и няма стари редове.
///
/// Стига се до M0021 по име, не „до последната“: иначе следващата миграция чупи
/// този тест, без да е сгрешила.
/// </summary>
public class MigrationM0021Tests
{
    private const string Predi = "M0020_PriceHistoryPeriod";
    private const string Tazi = "M0021_Inventory";

    private static readonly Guid BezDvizheniya = Guid.NewGuid();
    private static readonly Guid Nula = Guid.NewGuid();
    private static readonly Guid BezNachalo = Guid.NewGuid();
    private static readonly Guid Tochen = Guid.NewGuid();

    [Fact]
    public async Task Starite_redove_poluchavat_nachalo_i_vsichko_se_vrashta()
    {
        await using var baza = NovaBaza("PeroDb_Test_M0021");

        await baza.Database.EnsureDeletedAsync();

        try
        {
            var migrator = baza.GetService<IMigrator>();

            await migrator.MigrateAsync(Predi);
            await baza.Database.ExecuteSqlRawAsync(StariRedove());

            Assert.Equal(2, await ChisloAsync(baza, GreshniRedove));

            await migrator.MigrateAsync(Tazi);

            // Точно два реда: нулата и вариантът, чиято книга вече излиза, нямат
            // какво да получат.
            Assert.Equal(
                [(BezDvizheniya, 7, 7), (BezNachalo, 10, 10)],
                await NachalniAsync(baza));
            Assert.Equal(SkladProverki.VsichkoENared, await SkladProverki.ProveriAsync(baza));

            Assert.Equal(4, await ChisloAsync(baza, "SELECT COUNT(*) FROM ProductVariants WHERE TrackStock = 1 AND StockStatus = 'OutOfStock'"));
            Assert.Equal(20, await ChisloAsync(baza, SborNaStock));

            // Началото стои преди всичко останало и е без автор.
            Assert.Equal(0, await ChisloAsync(baza,
                "SELECT COUNT(*) FROM StockMovements AS n JOIN StockMovements AS d ON d.ProductVariantId = n.ProductVariantId AND d.Id <> n.Id WHERE n.Kind = 'Initial' AND n.CreatedAt >= d.CreatedAt"));
            Assert.Equal(0, await ChisloAsync(baza,
                "SELECT COUNT(*) FROM StockMovements WHERE Kind = 'Initial' AND (UserId IS NOT NULL OR UserEmail IS NOT NULL OR Reason IS NOT NULL)"));

            await ProverkiteVBazataAsync(baza);

            // Доставка след миграцията: връщането назад я прави корекция.
            await baza.Database.ExecuteSqlRawAsync(Dostavka());
            await migrator.MigrateAsync(Predi);

            Assert.Equal(23, await ChisloAsync(baza, SborNaStock));
            Assert.Equal(0, await ChisloAsync(baza,
                "SELECT COUNT(*) FROM StockMovements WHERE Kind IN ('Initial', 'Receipt')"));
            Assert.Equal(1, await ChisloAsync(baza,
                "SELECT COUNT(*) FROM StockMovements WHERE Kind = 'Adjustment' AND Quantity = 3 AND Reason = N'Получена стока: Фактура 1834'"));
            Assert.Equal(0, await ChisloAsync(baza,
                "SELECT COUNT(*) FROM sys.tables WHERE name = 'Suppliers'"));
            Assert.Equal(0, await ChisloAsync(baza,
                "SELECT COUNT(*) FROM sys.columns WHERE name IN ('Gtin', 'Mpn', 'TrackStock', 'StockStatus', 'ExpectedOn', 'UnitCost', 'SupplierId')"));

            // И обратно напред: назад и напред е истинският път след грешка.
            await migrator.MigrateAsync(Tazi);

            Assert.Equal(SkladProverki.VsichkoENared, await SkladProverki.ProveriAsync(baza));
        }
        finally
        {
            await baza.Database.EnsureDeletedAsync();
        }
    }

    /// <summary>Двете проверки спират и запис, който подмине услугите.</summary>
    private static async Task ProverkiteVBazataAsync(PeroDbContext baza)
    {
        var podNula = await Assert.ThrowsAsync<SqlException>(() =>
            baza.Database.ExecuteSqlRawAsync("UPDATE ProductVariants SET Stock = -1"));

        Assert.Contains("CK_ProductVariants_Stock", podNula.Message, StringComparison.Ordinal);

        var cenaPriKorekciya = await Assert.ThrowsAsync<SqlException>(() =>
            baza.Database.ExecuteSqlRawAsync(
                "UPDATE StockMovements SET UnitCost = 5 WHERE Kind = 'Adjustment'"));

        Assert.Contains(
            "CK_StockMovements_DostavkaSamoPriPoluchavane",
            cenaPriKorekciya.Message,
            StringComparison.Ordinal);
    }

    private const string SborNaStock = "SELECT SUM(Stock) FROM ProductVariants";

    private const string GreshniRedove =
        "SELECT COUNT(*) FROM ProductVariants AS v WHERE v.Stock <> ISNULL((SELECT SUM(m.Quantity) FROM StockMovements AS m WHERE m.ProductVariantId = v.Id), 0)";

    private static string StariRedove()
    {
        var kategoriya = Guid.NewGuid();
        var marka = Guid.NewGuid();
        var produkt = Guid.NewGuid();

        string Variant(Guid id, int nalichnost, int poreden) =>
            $"INSERT INTO ProductVariants (Id, ProductId, AxisKey, Price, Stock, IsActive, SortOrder, CreatedAt) VALUES ('{id}', '{produkt}', N'os-{poreden}', 10, {nalichnost}, 1, {poreden}, '2026-10-01T08:00:00+00:00');";

        string Dvizhenie(Guid id, int kolko, int sled, string koga) =>
            $"INSERT INTO StockMovements (Id, ProductVariantId, Kind, Quantity, StockAfter, Reason, CreatedAt) VALUES (NEWID(), '{id}', 'Adjustment', {kolko}, {sled}, N'Преброено', '{koga}');";

        return $"""
            INSERT INTO Categories (Id, Path, Depth, Name, Slug, SortOrder, IsActive, ShowInMenu, CreatedAt)
            VALUES ('{kategoriya}', '/m21/', 0, N'М21', 'm21', 0, 1, 0, SYSDATETIMEOFFSET());
            INSERT INTO Brands (Id, Name, Slug, SortOrder, IsActive, CreatedAt)
            VALUES ('{marka}', N'М21', 'm21', 0, 1, SYSDATETIMEOFFSET());
            INSERT INTO Products (Id, Name, Slug, Kind, Status, CategoryId, BrandId, ShortDescription, Description, ManufacturerName, ManufacturerAddress, EngravingAllowed, SortOrder, CreatedAt)
            VALUES ('{produkt}', N'М21', 'm21', 'Instrument', 'Draft', '{kategoriya}', '{marka}', '', '', '', '', 0, 0, SYSDATETIMEOFFSET());
            {Variant(BezDvizheniya, 7, 0)}
            {Variant(Nula, 0, 1)}
            {Variant(BezNachalo, 8, 2)}
            {Dvizhenie(BezNachalo, -3, 7, "2026-10-02T08:00:00+00:00")}
            {Dvizhenie(BezNachalo, 1, 8, "2026-10-03T08:00:00+00:00")}
            {Variant(Tochen, 5, 3)}
            {Dvizhenie(Tochen, 5, 5, "2026-10-02T08:00:00+00:00")}
            """;
    }

    private static string Dostavka()
    {
        var dostavchik = Guid.NewGuid();

        return $"""
            INSERT INTO Suppliers (Id, Name, CreatedAt) VALUES ('{dostavchik}', N'Пен Трейд ЕООД', SYSDATETIMEOFFSET());
            UPDATE ProductVariants SET Stock = Stock + 3 WHERE Id = '{Nula}';
            INSERT INTO StockMovements (Id, ProductVariantId, Kind, Quantity, StockAfter, Reason, UnitCost, SupplierId, CreatedAt)
            VALUES (NEWID(), '{Nula}', 'Receipt', 3, 3, N'Фактура 1834', 41.20, '{dostavchik}', SYSDATETIMEOFFSET());
            """;
    }

    private static async Task<int> ChisloAsync(PeroDbContext baza, string zayavka)
    {
        await baza.Database.OpenConnectionAsync();
        await using var komanda = baza.Database.GetDbConnection().CreateCommand();
        komanda.CommandText = zayavka;

        return Convert.ToInt32(await komanda.ExecuteScalarAsync(), System.Globalization.CultureInfo.InvariantCulture);
    }

    private static async Task<(Guid, int, int)[]> NachalniAsync(PeroDbContext baza)
    {
        var redove = await baza.StockMovements
            .AsNoTracking()
            .Where(red => red.Kind == "Initial")
            .Select(red => new { red.ProductVariantId, red.Quantity, red.StockAfter })
            .ToListAsync();

        return [.. redove.OrderBy(red => red.Quantity)
            .Select(red => (red.ProductVariantId, red.Quantity, red.StockAfter))];
    }

    /// <summary>Отделна база на същия сървър. Името трябва да съдържа „Test“.</summary>
    internal static PeroDbContext NovaBaza(string ime)
    {
        var vrazka = new SqlConnectionStringBuilder(PeroApiFactory.RazrieshiVrazka())
        {
            InitialCatalog = ime,
        };

        return new PeroDbContext(
            new DbContextOptionsBuilder<PeroDbContext>().UseSqlServer(vrazka.ConnectionString).Options,
            new DateTimeService(),
            new Nikoy());
    }

    private sealed class Nikoy : ICurrentUser
    {
        public Guid? UserId => null;

        public string? Email => null;

        public string? Ip => null;

        public bool IsAuthenticated => false;

        public bool IsInRole(string role) => false;
    }
}
