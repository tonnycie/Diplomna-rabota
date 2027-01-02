using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Pero.Infrastructure.Persistence;

namespace Pero.IntegrationTests;

/// <summary>
/// Самата миграция M0037 (блогът): само шест нови таблици, старите остават със
/// същите колони и редове, а назад всичко пада чисто. Със своя база, по същата
/// причина като при M0021.
/// </summary>
public class MigrationM0037Tests
{
    private const string Predi = "M0036_PotrebitelskiImenaIRoli";
    private const string Tazi = "M0037_Blog";

    private static readonly string[] Novi =
    [
        "BlogPosts", "BlogCategories", "BlogTags", "BlogPostCategories", "BlogPostTags", "BlogComments",
    ];

    [Fact]
    public async Task Blogat_samo_dobavya_shest_tablitsi()
    {
        await using var baza = MigrationM0021Tests.NovaBaza("PeroDb_Test_M0037");

        await baza.Database.EnsureDeletedAsync();

        try
        {
            var migrator = baza.GetService<IMigrator>();

            await migrator.MigrateAsync(Predi);

            // Един стар ред преди миграцията: категория на каталога.
            await baza.Database.ExecuteSqlRawAsync(
                "INSERT INTO Categories (Id, Name, Slug, Path, Depth, SortOrder, IsActive, ShowInMenu, CreatedAt) "
                + "VALUES ('11111111-1111-1111-1111-111111111111', N'Писалки', 'pisalki', "
                + "'/11111111111111111111111111111111/', 0, 0, 1, 1, SYSDATETIMEOFFSET())");

            var tablitsiPredi = await ChisloAsync(baza, "SELECT COUNT(*) FROM sys.tables");
            var koloniPredi = await ChisloAsync(baza, "SELECT COUNT(*) FROM sys.columns c JOIN sys.tables t ON t.object_id = c.object_id");
            var kluchovePredi = await ChisloAsync(baza, "SELECT COUNT(*) FROM sys.foreign_keys");

            await migrator.MigrateAsync(Tazi);

            // Точно шест нови таблици, всичките празни.
            Assert.Equal(tablitsiPredi + 6, await ChisloAsync(baza, "SELECT COUNT(*) FROM sys.tables"));

            foreach (var tablitsa in Novi)
            {
                Assert.Equal(0, await ChisloAsync(baza, $"SELECT COUNT(*) FROM [{tablitsa}]"));
            }

            // Старите таблици са с колоните си: новите колони са само в новите таблици.
            var noviKoloni = await ChisloAsync(baza,
                "SELECT COUNT(*) FROM sys.columns c JOIN sys.tables t ON t.object_id = c.object_id "
                + "WHERE t.name IN ('" + string.Join("','", Novi) + "')");

            Assert.Equal(koloniPredi + noviKoloni, await ChisloAsync(baza,
                "SELECT COUNT(*) FROM sys.columns c JOIN sys.tables t ON t.object_id = c.object_id"));

            // Чуждите ключове: новите са точно ключовете на новите таблици (девет).
            var noviKluchove = await ChisloAsync(baza,
                "SELECT COUNT(*) FROM sys.foreign_keys fk JOIN sys.tables t ON t.object_id = fk.parent_object_id "
                + "WHERE t.name IN ('" + string.Join("','", Novi) + "')");

            Assert.Equal(9, noviKluchove);
            Assert.Equal(kluchovePredi + noviKluchove, await ChisloAsync(baza, "SELECT COUNT(*) FROM sys.foreign_keys"));

            // Старият ред е на мястото си.
            Assert.Equal(1, await ChisloAsync(baza, "SELECT COUNT(*) FROM Categories WHERE Slug = 'pisalki'"));

            // Уникалните адреси са в базата.
            Assert.Equal(3, await ChisloAsync(baza,
                "SELECT COUNT(*) FROM sys.indexes i JOIN sys.tables t ON t.object_id = i.object_id "
                + "WHERE i.is_unique = 1 AND i.is_primary_key = 0 AND t.name IN ('BlogPosts', 'BlogCategories', 'BlogTags')"));

            // Назад: шестте падат, старото остава.
            await migrator.MigrateAsync(Predi);

            Assert.Equal(tablitsiPredi, await ChisloAsync(baza, "SELECT COUNT(*) FROM sys.tables"));
            Assert.Equal(1, await ChisloAsync(baza, "SELECT COUNT(*) FROM Categories WHERE Slug = 'pisalki'"));

            // Назад и пак напред е истинският път след грешка.
            await migrator.MigrateAsync(Tazi);

            Assert.Equal(0, await ChisloAsync(baza, "SELECT COUNT(*) FROM BlogPosts"));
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
