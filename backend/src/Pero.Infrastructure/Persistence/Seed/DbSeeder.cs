using System.Globalization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Pero.Domain.Carts;
using Pero.Domain.Common;
using Pero.Domain.Identity;
using Pero.Domain.Settings;

namespace Pero.Infrastructure.Persistence.Seed;

public static class DbSeeder
{
    /// <summary>
    /// Прилага миграциите, създава ролите, администратора и настройките по
    /// подразбиране. <paramref name="includeDevProfiles"/> добавя управител и
    /// редактор за разработка; тестовете си създават свои и подават false.
    /// </summary>
    public static async Task SeedAsync(
        IServiceProvider services,
        string adminEmail,
        string adminPassword,
        bool includeDevProfiles,
        CancellationToken cancellationToken = default)
    {
        var context = services.GetRequiredService<PeroDbContext>();
        var roleManager = services.GetRequiredService<RoleManager<AppRole>>();
        var userManager = services.GetRequiredService<UserManager<AppUser>>();
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("DbSeeder");

        await context.Database.MigrateAsync(cancellationToken);

        // `Vsichki`, не `All`: вторият е само служебните роли (онези, които
        // администраторът присвоява), а базата трябва да има и клиентската —
        // регистрацията от витрината я присвоява (Р84).
        foreach (var roleName in Roles.Vsichki)
        {
            if (await roleManager.RoleExistsAsync(roleName))
            {
                continue;
            }

            var created = await roleManager.CreateAsync(new AppRole(roleName));
            if (!created.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Ролята {roleName} не беше създадена: {Describe(created)}");
            }

            logger.LogInformation("Създадена роля {Role}", roleName);
        }

        await SazdayProfilAsync(
            userManager, logger, adminEmail, adminPassword, Roles.Administrator, "Администратор");

        // Управител и редактор за разработка. Флаг, а не проверка на средата:
        // `PeroApiFactory` вика този сеед направо и подминава условието в
        // `Program.cs`, тоест „само в Development“ не важи за тестовете. Те си
        // създават свои петима — с обща парола и един изключен — и ако сеедът
        // е направил двата профила преди тях, създаването им пада.
        //
        // Скриптовете в `tools/` влизат именно с тези профили, за да проверят
        // правата по политики: че управителят получава 403 за потребителите, а
        // редакторът вижда медийната библиотека, но не може да трие от нея.
        //
        // В продукция не се създават: там администраторът ги прави с покана
        // и всеки си задава своя парола.
        if (includeDevProfiles)
        {
            foreach (var (imeyl, rolya, ime) in ProfiliZaRazrabotka)
            {
                await SazdayProfilAsync(userManager, logger, imeyl, adminPassword, rolya, ime);
            }
        }

        await SeedSettingsAsync(context, cancellationToken);
    }

    /// <summary>
    /// Профилите за проверка на правата. Имейлите са фиксирани, защото
    /// скриптовете в `tools/` ги изписват — за разлика от администратора,
    /// който идва от настройките, защото е истинският собственик на
    /// инсталацията.
    /// </summary>
    private static readonly (string Imeyl, string Rolya, string Ime)[] ProfiliZaRazrabotka =
    [
        ("upravitel@pero.bg", Roles.Manager, "Управител"),
        ("redaktor@pero.bg", Roles.Editor, "Редактор"),
    ];

    private static async Task SazdayProfilAsync(
        UserManager<AppUser> userManager,
        ILogger logger,
        string imeyl,
        string parola,
        string rolya,
        string ime)
    {
        // Съществуващият профил не се пипа: сеедът върви при всяко вдигане и
        // пренаписването би върнало паролата на всеки, който си я е сменил.
        if (await userManager.FindByEmailAsync(imeyl) is not null)
        {
            return;
        }

        var profil = new AppUser
        {
            UserName = imeyl,
            Email = imeyl,
            EmailConfirmed = true,
            FirstName = ime,
            CreatedAt = DateTimeOffset.UtcNow,
        };

        var sazdaden = await userManager.CreateAsync(profil, parola);

        if (!sazdaden.Succeeded)
        {
            throw new InvalidOperationException(
                $"Профилът {imeyl} не беше създаден: {Describe(sazdaden)}");
        }

        var prisvoena = await userManager.AddToRoleAsync(profil, rolya);

        if (!prisvoena.Succeeded)
        {
            throw new InvalidOperationException(
                $"Ролята на {imeyl} не беше присвоена: {Describe(prisvoena)}");
        }

        logger.LogInformation("Създаден профил {Email} с роля {Role}", imeyl, rolya);
    }

    private static async Task SeedSettingsAsync(PeroDbContext context, CancellationToken cancellationToken)
    {
        var defaults = new Dictionary<string, string>
        {
            ["Site.Name"] = "Перо",
            ["Site.Tagline"] = "Писалки и аксесоари за писане",
            ["Site.Email"] = "info@pero.bg",
            ["Site.Phone"] = "+359 2 123 4567",
            ["Site.Address"] = "гр. София, бул. „Витоша“ 1",
            ["Site.WorkingHours"] = "Понеделник – петък, 10:00 – 19:00",

            // Прагът за безплатна доставка, както е в макетите (Етап 10, Р101).
            // Точка за десетичен знак: чете се с InvariantCulture, за да не
            // зависи сумата от езика на сървъра.
            [ShopSettingKeys.PragBezplatnaDostavka] =
                FreeShipping.PragPoPodrazbirane.ToString(CultureInfo.InvariantCulture),
        };

        var existing = await context.SiteSettings
            .Select(setting => setting.Key)
            .ToListAsync(cancellationToken);

        var missing = defaults
            .Where(pair => !existing.Contains(pair.Key))
            .Select(pair => new SiteSetting
            {
                Key = pair.Key,
                Value = pair.Value,
                UpdatedAt = DateTimeOffset.UtcNow,
            })
            .ToList();

        if (missing.Count == 0)
        {
            return;
        }

        context.SiteSettings.AddRange(missing);
        await context.SaveChangesAsync(cancellationToken);
    }

    private static string Describe(IdentityResult result) =>
        string.Join("; ", result.Errors.Select(error => $"{error.Code}: {error.Description}"));
}