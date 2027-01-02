using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Pero.Domain.Blog;
using Pero.Infrastructure.Persistence;

namespace Pero.IntegrationTests;

/// <summary>
/// Миграцията M0038 (шаблонът на публикацията, довършване на блога, Етап 3):
/// само една нова колона в `BlogPosts`; стара публикация отпреди нея е
/// „Стандартен“ и се чете през днешния модел; назад колоната пада чисто.
/// </summary>
public class MigrationM0038Tests
{
    private const string Predi = "M0037_Blog";
    private const string Tazi = "M0038_BlogShablon";

    private static readonly Guid Stara = Guid.Parse("33333333-3333-3333-3333-333333333333");

    [Fact]
    public async Task Shablonat_e_edna_kolona_i_starite_sa_standartni()
    {
        await using var baza = MigrationM0021Tests.NovaBaza("PeroDb_Test_M0038");

        await baza.Database.EnsureDeletedAsync();

        try
        {
            var migrator = baza.GetService<IMigrator>();

            await migrator.MigrateAsync(Predi);

            // Стара публикация отпреди миграцията — с автора си.
            await baza.Database.ExecuteSqlRawAsync(
                "INSERT INTO Users (Id, CreatedAt, IsActive, EmailConfirmed, PhoneNumberConfirmed, TwoFactorEnabled, LockoutEnabled, AccessFailedCount) "
                + "VALUES ('22222222-2222-2222-2222-222222222222', SYSDATETIMEOFFSET(), 1, 1, 0, 0, 0, 0)");
            await baza.Database.ExecuteSqlRawAsync(
                "INSERT INTO BlogPosts (Id, Title, Slug, ContentHtml, Status, PublishedAt, AuthorId, CommentsEnabled, CreatedAt) "
                + "VALUES ('33333333-3333-3333-3333-333333333333', N'Стара статия', 'stara-statiya', N'<p>Текст.</p>', 'Published', SYSDATETIMEOFFSET(), "
                + "'22222222-2222-2222-2222-222222222222', 1, SYSDATETIMEOFFSET())");

            var tablitsiPredi = await ChisloAsync(baza, "SELECT COUNT(*) FROM sys.tables");
            var koloniPredi = await ChisloAsync(baza, "SELECT COUNT(*) FROM sys.columns c JOIN sys.tables t ON t.object_id = c.object_id");
            var koloniVPubl = await ChisloAsync(baza, "SELECT COUNT(*) FROM sys.columns WHERE object_id = OBJECT_ID('BlogPosts')");
            var indeksiPredi = await ChisloAsync(baza, "SELECT COUNT(*) FROM sys.indexes");
            var kluchovePredi = await ChisloAsync(baza, "SELECT COUNT(*) FROM sys.foreign_keys");

            await migrator.MigrateAsync(Tazi);

            // Точно една нова колона, и тя е в `BlogPosts`; таблици, индекси и ключове — същите.
            Assert.Equal(tablitsiPredi, await ChisloAsync(baza, "SELECT COUNT(*) FROM sys.tables"));
            Assert.Equal(koloniPredi + 1, await ChisloAsync(baza, "SELECT COUNT(*) FROM sys.columns c JOIN sys.tables t ON t.object_id = c.object_id"));
            Assert.Equal(koloniVPubl + 1, await ChisloAsync(baza, "SELECT COUNT(*) FROM sys.columns WHERE object_id = OBJECT_ID('BlogPosts')"));
            Assert.Equal(indeksiPredi, await ChisloAsync(baza, "SELECT COUNT(*) FROM sys.indexes"));
            Assert.Equal(kluchovePredi, await ChisloAsync(baza, "SELECT COUNT(*) FROM sys.foreign_keys"));

            // Колоната: низ до 16 знака, задължителна.
            Assert.Equal(1, await ChisloAsync(baza,
                "SELECT COUNT(*) FROM sys.columns WHERE object_id = OBJECT_ID('BlogPosts') AND name = 'Template' "
                + "AND is_nullable = 0 AND max_length = 32 AND TYPE_NAME(user_type_id) = 'nvarchar'"));

            // Старата е „Стандартен“ — в базата и през днешния модел.
            Assert.Equal(1, await ChisloAsync(baza, $"SELECT COUNT(*) FROM BlogPosts WHERE Id = '{Stara}' AND Template = N'Standard'"));

            var procheten = await baza.BlogPosts.AsNoTracking().SingleAsync(red => red.Id == Stara);

            Assert.Equal(BlogTemplate.Standard, procheten.Template);
            Assert.Equal("Стара статия", procheten.Title);

            // Назад: колоната пада, публикацията остава.
            await migrator.MigrateAsync(Predi);

            Assert.Equal(koloniPredi, await ChisloAsync(baza, "SELECT COUNT(*) FROM sys.columns c JOIN sys.tables t ON t.object_id = c.object_id"));
            Assert.Equal(1, await ChisloAsync(baza, $"SELECT COUNT(*) FROM BlogPosts WHERE Id = '{Stara}'"));

            // И пак напред.
            await migrator.MigrateAsync(Tazi);

            Assert.Equal(1, await ChisloAsync(baza, $"SELECT COUNT(*) FROM BlogPosts WHERE Template = N'Standard'"));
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
