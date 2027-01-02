using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Pero.Infrastructure.Persistence;

namespace Pero.IntegrationTests;

/// <summary>
/// Миграцията M0039 (класове, данъци и „Печалба“, Етап 3): двете нови таблици и
/// колоните; старата поръчка остава същата; текстовете на методите се сменят само
/// когато са засетите; доставната цена се попълва от получената стока; назад
/// текстът на офиса се съкращава, преди колоната да се стесни.
/// </summary>
public class MigrationM0039Tests
{
    private const string Predi = "M0038_BlogShablon";
    private const string Tazi = "M0039_KlasoveDanatsiPechalba";

    private static readonly Guid SDostavki = Guid.Parse("39000000-0000-0000-0000-000000000001");
    private static readonly Guid BezDostavki = Guid.Parse("39000000-0000-0000-0000-000000000002");
    private static readonly Guid BezCena = Guid.Parse("39000000-0000-0000-0000-000000000003");
    private static readonly Guid Porachka = Guid.Parse("39000000-0000-0000-0000-0000000000a1");

    /// <summary>Колоните на поръчката и реда ѝ отпреди M0039 — те не бива да мръднат.</summary>
    private const string HeshNaPorachkite =
        "SELECT CHECKSUM_AGG(CHECKSUM(Id, Number, Status, Email, ShippingCode, ShippingName, Carrier, OfficeLabel, City, "
        + "Subtotal, Discount, ShippingCost, Total, NetAmount, TaxAmount, VatRate, CreatedAt)) FROM Orders";

    private const string HeshNaRedovete =
        "SELECT CHECKSUM_AGG(CHECKSUM(Id, OrderId, ProductVariantId, ProductName, Quantity, UnitPrice, LineTotal, VatRate)) FROM OrderItems";

    [Fact]
    public async Task Poracha_ostava_tekstovete_sa_samo_zasetite_a_dostavnata_cena_se_popalva()
    {
        await using var baza = MigrationM0021Tests.NovaBaza("PeroDb_Test_M0039");

        await baza.Database.EnsureDeletedAsync();

        try
        {
            var migrator = baza.GetService<IMigrator>();

            await migrator.MigrateAsync(Predi);
            await baza.Database.ExecuteSqlRawAsync(StariRedove());

            var porachkiPredi = await ChisloAsync(baza, HeshNaPorachkite);
            var redovePredi = await ChisloAsync(baza, HeshNaRedovete);
            var tablitsiPredi = await ChisloAsync(baza, "SELECT COUNT(*) FROM sys.tables");

            await migrator.MigrateAsync(Tazi);

            // Двете нови таблици и колоните.
            Assert.Equal(tablitsiPredi + 2, await ChisloAsync(baza, "SELECT COUNT(*) FROM sys.tables"));
            Assert.Equal(1, await KolonaAsync(baza, "ShippingClasses", "Name", "nvarchar", 120, nullable: false));
            Assert.Equal(1, await KolonaAsync(baza, "TaxYears", "LegalForm", "nvarchar", 32, nullable: false));
            Assert.Equal(1, await KolonaAsync(baza, "ProductVariants", "CostPrice", "decimal", 9, nullable: true));
            Assert.Equal(1, await KolonaAsync(baza, "ProductVariants", "ShippingClassId", "uniqueidentifier", 16, nullable: true));
            Assert.Equal(1, await KolonaAsync(baza, "ShippingMethods", "CourierCost", "decimal", 9, nullable: true));
            Assert.Equal(1, await KolonaAsync(baza, "Orders", "ShippingSurcharge", "decimal", 9, nullable: false));
            Assert.Equal(1, await KolonaAsync(baza, "Orders", "OfficeLabel", "nvarchar", 1000, nullable: true));
            Assert.Equal(1, await KolonaAsync(baza, "Orders", "OfficeCode", "nvarchar", 40, nullable: true));
            Assert.Equal(1, await KolonaAsync(baza, "OrderItems", "UnitCost", "decimal", 9, nullable: true));

            // Старата поръчка е същата, а новите ѝ полета са празни — без доставна цена (Р327).
            Assert.Equal(porachkiPredi, await ChisloAsync(baza, HeshNaPorachkite));
            Assert.Equal(redovePredi, await ChisloAsync(baza, HeshNaRedovete));
            Assert.Equal(1, await ChisloAsync(baza,
                $"SELECT COUNT(*) FROM Orders WHERE Id = '{Porachka}' AND ShippingSurcharge = 0 AND ShippingClassName IS NULL "
                + "AND CourierCost IS NULL AND OfficeCode IS NULL"));
            Assert.Equal(0, await ChisloAsync(baza, "SELECT COUNT(*) FROM OrderItems WHERE UnitCost IS NOT NULL"));

            // Доставната цена: (20 × 40,00 + 10 × 46,00) / 30 = 42,0000; без доставки
            // и с доставка без цена — празна.
            Assert.Equal(42.0000m, await StoynostAsync(baza, $"SELECT CostPrice FROM ProductVariants WHERE Id = '{SDostavki}'"));
            Assert.Null(await StoynostAsync(baza, $"SELECT CostPrice FROM ProductVariants WHERE Id = '{BezDostavki}'"));
            Assert.Null(await StoynostAsync(baza, $"SELECT CostPrice FROM ProductVariants WHERE Id = '{BezCena}'"));

            // Засетият ред на „До офис“ получава новия текст; преименуваният от
            // собственика `locker` остава, какъвто е.
            Assert.Equal(1, await ChisloAsync(baza,
                "SELECT COUNT(*) FROM ShippingMethods WHERE Code = 'office' AND Description = N'избираш го от картата на куриера'"));
            Assert.Equal(1, await ChisloAsync(baza,
                "SELECT COUNT(*) FROM ShippingMethods WHERE Code = 'locker' AND Name = N'Автомат Еконт 24/7' AND Carrier = N'Еконт'"));

            // Текст на офис от картата до 500 знака влиза.
            await baza.Database.ExecuteSqlAsync(
                $"UPDATE Orders SET OfficeLabel = REPLICATE(N'Я', 450), OfficeCode = N'867' WHERE Id = {Porachka}");

            // Назад: текстът се съкращава до 300, преди колоната да се стесни;
            // текстът на „До офис“ се връща, чуждото име не се пипа.
            await migrator.MigrateAsync(Predi);

            Assert.Equal(tablitsiPredi, await ChisloAsync(baza, "SELECT COUNT(*) FROM sys.tables"));
            Assert.Equal(1, await KolonaAsync(baza, "Orders", "OfficeLabel", "nvarchar", 600, nullable: true));
            Assert.Equal(300, await ChisloAsync(baza, $"SELECT LEN(OfficeLabel) FROM Orders WHERE Id = '{Porachka}'"));
            Assert.Equal(1, await ChisloAsync(baza,
                "SELECT COUNT(*) FROM ShippingMethods WHERE Code = 'office' AND Description = N'над 400 офиса в страната'"));
            Assert.Equal(1, await ChisloAsync(baza,
                "SELECT COUNT(*) FROM ShippingMethods WHERE Code = 'locker' AND Name = N'Автомат Еконт 24/7' AND Carrier = N'Еконт'"));

            // Засетият `locker` става „на Еконт или Спиди“, без превозвач (Р317), и
            // се връща обратно назад.
            await baza.Database.ExecuteSqlRawAsync(
                "UPDATE ShippingMethods SET Name = N'До автомат на Еконт' WHERE Code = 'locker'");

            await migrator.MigrateAsync(Tazi);

            Assert.Equal(1, await ChisloAsync(baza,
                "SELECT COUNT(*) FROM ShippingMethods WHERE Code = 'locker' AND Name = N'До автомат на Еконт или Спиди' AND Carrier IS NULL"));

            await migrator.MigrateAsync(Predi);

            Assert.Equal(1, await ChisloAsync(baza,
                "SELECT COUNT(*) FROM ShippingMethods WHERE Code = 'locker' AND Name = N'До автомат на Еконт' AND Carrier = N'Еконт'"));

            // И пак напред — днешният модел чете старата поръчка.
            await migrator.MigrateAsync(Tazi);

            var prochetena = await baza.Orders.AsNoTracking().Include(red => red.Items).SingleAsync(red => red.Id == Porachka);

            Assert.Equal(0m, prochetena.ShippingSurcharge);
            Assert.Null(prochetena.CourierCost);
            Assert.Null(Assert.Single(prochetena.Items).UnitCost);
        }
        finally
        {
            await baza.Database.EnsureDeletedAsync();
        }
    }

    private static string StariRedove()
    {
        var kategoriya = Guid.NewGuid();
        var marka = Guid.NewGuid();
        var produkt = Guid.NewGuid();

        string Variant(Guid id, int nalichnost, int poreden) =>
            "INSERT INTO ProductVariants (Id, ProductId, AxisKey, Price, Stock, IsActive, SortOrder, CreatedAt) "
            + $"VALUES ('{id}', '{produkt}', N'os-{poreden}', 120, {nalichnost}, 1, {poreden}, '2026-10-01T08:00:00+00:00');";

        string Poluchena(Guid id, int kolko, string cena) =>
            "INSERT INTO StockMovements (Id, ProductVariantId, Kind, Quantity, StockAfter, UnitCost, CreatedAt) "
            + $"VALUES (NEWID(), '{id}', 'Receipt', {kolko}, {kolko}, {cena}, SYSDATETIMEOFFSET());";

        return $"""
            INSERT INTO Categories (Id, Path, Depth, Name, Slug, SortOrder, IsActive, ShowInMenu, CreatedAt)
            VALUES ('{kategoriya}', '/m39/', 0, N'М39', 'm39', 0, 1, 0, SYSDATETIMEOFFSET());
            INSERT INTO Brands (Id, Name, Slug, SortOrder, IsActive, CreatedAt)
            VALUES ('{marka}', N'М39', 'm39', 0, 1, SYSDATETIMEOFFSET());
            INSERT INTO Products (Id, Name, Slug, Kind, Status, CategoryId, BrandId, ShortDescription, Description, ManufacturerName, ManufacturerAddress, EngravingAllowed, SortOrder, CreatedAt)
            VALUES ('{produkt}', N'Писалка М39', 'm39', 'Instrument', 'Draft', '{kategoriya}', '{marka}', '', '', '', '', 0, 0, SYSDATETIMEOFFSET());
            {Variant(SDostavki, 30, 0)}
            {Variant(BezDostavki, 5, 1)}
            {Variant(BezCena, 4, 2)}
            {Poluchena(SDostavki, 20, "40.00")}
            {Poluchena(SDostavki, 10, "46.00")}
            {Poluchena(BezCena, 4, "NULL")}

            INSERT INTO ShippingMethods (Id, Code, Name, Description, Carrier, Price, LeadTimeDaysMin, LeadTimeDaysMax, RequiresOffice, IsActive, SortOrder, CreatedAt)
            VALUES (NEWID(), N'office', N'До офис на Еконт или Спиди', N'над 400 офиса в страната', NULL, 1.99, 1, 1, 1, 1, 0, SYSDATETIMEOFFSET()),
                   (NEWID(), N'locker', N'Автомат Еконт 24/7', N'24/7, без чакане на опашка', N'Еконт', 1.49, 1, 1, 1, 1, 2, SYSDATETIMEOFFSET());

            INSERT INTO Orders (Id, Number, Status, PaymentState, Email, Phone, CustomerName, AccessToken, ShippingCode, ShippingName, Carrier, OfficeLabel, City,
                                DeliveryFrom, DeliveryTo, PaymentCode, PaymentName, Subtotal, Discount, ShippingCost, Total, NetAmount, TaxAmount, VatRate, WantsInvoice, CreatedAt)
            VALUES ('{Porachka}', N'PERO-2026-000039', N'Delivered', N'Paid', N'm39@pero.test', N'0888000039', N'Стара Поръчка', N'token-m39', N'office',
                    N'До офис на Еконт или Спиди', N'Еконт', REPLICATE(N'Ж', 300), N'Пловдив', '2026-12-02', '2026-12-02', N'cod', N'Наложен платеж',
                    120.00, 0, 1.99, 121.99, 101.66, 20.33, 0.2000, 0, '2026-12-01T10:00:00+00:00');
            INSERT INTO OrderItems (Id, OrderId, ProductVariantId, ProductName, Quantity, UnitPrice, LineTotal, VatRate, CreatedAt)
            VALUES (NEWID(), '{Porachka}', '{SDostavki}', N'Писалка М39', 1, 120.00, 120.00, 0.2000, '2026-12-01T10:00:00+00:00');
            """;
    }

    private static Task<int> KolonaAsync(PeroDbContext baza, string tablica, string kolona, string tip, int bayta, bool nullable) =>
        ChisloAsync(baza,
            $"SELECT COUNT(*) FROM sys.columns WHERE object_id = OBJECT_ID('{tablica}') AND name = '{kolona}' "
            + $"AND TYPE_NAME(user_type_id) = '{tip}' AND max_length = {bayta} AND is_nullable = {(nullable ? 1 : 0)}");

    private static async Task<int> ChisloAsync(PeroDbContext baza, string zayavka) =>
        Convert.ToInt32(await StoynostAsync(baza, zayavka), System.Globalization.CultureInfo.InvariantCulture);

    private static async Task<object?> StoynostAsync(PeroDbContext baza, string zayavka)
    {
        await baza.Database.OpenConnectionAsync();
        await using var komanda = baza.Database.GetDbConnection().CreateCommand();
        komanda.CommandText = zayavka;

        var stoynost = await komanda.ExecuteScalarAsync();

        return stoynost is DBNull ? null : stoynost;
    }
}
