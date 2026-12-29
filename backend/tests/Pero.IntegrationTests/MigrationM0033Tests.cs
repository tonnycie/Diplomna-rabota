using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Pero.Infrastructure.Persistence;

namespace Pero.IntegrationTests;

/// <summary>
/// Самата миграция M0033: старите стойности на атрибути са непокътнати, а
/// „Description“ тръгва празно — колоната е nullable и старите термини работят
/// без преливане. Със своя база, по същата причина като при M0021.
/// </summary>
public class MigrationM0033Tests
{
    private const string Predi = "M0032_KategoriyaSadarzhanie";
    private const string Tazi = "M0033_OpisanieNaStoynost";

    [Fact]
    public async Task Starite_stoynosti_ostavat_a_opisanieto_tragva_prazno()
    {
        await using var baza = MigrationM0021Tests.NovaBaza("PeroDb_Test_M0033");

        await baza.Database.EnsureDeletedAsync();

        try
        {
            var migrator = baza.GetService<IMigrator>();

            await migrator.MigrateAsync(Predi);
            await baza.Database.ExecuteSqlRawAsync(StariRedove());

            await migrator.MigrateAsync(Tazi);

            // Старите редове са си там, всичките с празно описание.
            Assert.Equal(2, await ChisloAsync(
                baza, "SELECT COUNT(*) FROM AttributeValues"));
            Assert.Equal(2, await ChisloAsync(
                baza, "SELECT COUNT(*) FROM AttributeValues WHERE Description IS NULL"));

            // Колоната приема текст — и то кирилица, не отрязан ASCII.
            await baza.Database.ExecuteSqlRawAsync(
                "UPDATE AttributeValues SET Description = N'Извънтънко перо за ситен почерк.'"
                + " WHERE Slug = 'm33-ef'");

            Assert.Equal(1, await ChisloAsync(baza,
                "SELECT COUNT(*) FROM AttributeValues"
                + " WHERE Description = N'Извънтънко перо за ситен почерк.'"));

            // Назад: колоната пада, редовете остават.
            await migrator.MigrateAsync(Predi);

            Assert.Equal(0, await ChisloAsync(baza,
                "SELECT COUNT(*) FROM sys.columns WHERE name = 'Description'"
                + " AND object_id = OBJECT_ID('AttributeValues')"));
            Assert.Equal(2, await ChisloAsync(
                baza, "SELECT COUNT(*) FROM AttributeValues"));

            // Назад и пак напред е истинският път след грешка.
            await migrator.MigrateAsync(Tazi);

            Assert.Equal(2, await ChisloAsync(
                baza, "SELECT COUNT(*) FROM AttributeValues WHERE Description IS NULL"));
        }
        finally
        {
            await baza.Database.EnsureDeletedAsync();
        }
    }

    /// <summary>Атрибут с две стойности, какъвто го пише схемата на M0032.</summary>
    private static string StariRedove()
    {
        var atribut = Guid.NewGuid();

        return $"""
            INSERT INTO Attributes (Id, Name, Slug, InputKind, IsVariantAxis, IsFilterable, SortOrder, IsActive, CreatedAt)
            VALUES ('{atribut}', N'Дебелина на перото м33', 'm33-pero', 'Select', 0, 0, 0, 1, SYSDATETIMEOFFSET());
            INSERT INTO AttributeValues (Id, AttributeId, Name, ShortLabel, Slug, SortOrder, IsActive, CreatedAt)
            VALUES ('{Guid.NewGuid()}', '{atribut}', N'EF — извънтънко', N'EF', 'm33-ef', 0, 1, SYSDATETIMEOFFSET()),
                   ('{Guid.NewGuid()}', '{atribut}', N'F — тънко', N'F', 'm33-f', 1, 1, SYSDATETIMEOFFSET());
            """;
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
