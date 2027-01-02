using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Pero.Infrastructure.Persistence;

namespace Pero.IntegrationTests;

/// <summary>
/// Самата миграция M0035 (кошчето + настройките на имейлите): колоната
/// `TrashedAt` тръгва празна, таблицата `EmailSettings` приема ред, а назад
/// всичко пада чисто. Със своя база, по същата причина като при M0021.
/// </summary>
public class MigrationM0035Tests
{
    private const string Predi = "M0034_MarkaYerarhiyaISadarzhanie";
    private const string Tazi = "M0035_KoshcheIEmailNastroyki";

    [Fact]
    public async Task Koshcheto_i_nastroykite_se_razgavat_i_sgavat_chisto()
    {
        await using var baza = MigrationM0021Tests.NovaBaza("PeroDb_Test_M0035");

        await baza.Database.EnsureDeletedAsync();

        try
        {
            var migrator = baza.GetService<IMigrator>();

            await migrator.MigrateAsync(Predi);
            await migrator.MigrateAsync(Tazi);

            // Колоната я има и е nullable: старите поръчки не са в кошчето.
            Assert.Equal(1, await ChisloAsync(baza,
                "SELECT COUNT(*) FROM sys.columns WHERE name = 'TrashedAt'"
                + " AND object_id = OBJECT_ID('Orders') AND is_nullable = 1"));

            // Таблицата на настройките приема ред с кирилица в ключа — няма,
            // но дължината и типът да са верни.
            await baza.Database.ExecuteSqlRawAsync(
                "INSERT INTO EmailSettings (Kind, Enabled) VALUES ('order.accepted', 0)");

            Assert.Equal(1, await ChisloAsync(baza,
                "SELECT COUNT(*) FROM EmailSettings WHERE Kind = 'order.accepted' AND Enabled = 0"));

            // Назад: и колоната, и таблицата падат.
            await migrator.MigrateAsync(Predi);

            Assert.Equal(0, await ChisloAsync(baza,
                "SELECT COUNT(*) FROM sys.columns WHERE name = 'TrashedAt'"
                + " AND object_id = OBJECT_ID('Orders')"));
            Assert.Equal(0, await ChisloAsync(baza,
                "SELECT COUNT(*) FROM sys.tables WHERE name = 'EmailSettings'"));

            // Назад и пак напред е истинският път след грешка.
            await migrator.MigrateAsync(Tazi);

            Assert.Equal(0, await ChisloAsync(baza, "SELECT COUNT(*) FROM EmailSettings"));
        }
        finally
        {
            await baza.Database.EnsureDeletedAsync();
        }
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
