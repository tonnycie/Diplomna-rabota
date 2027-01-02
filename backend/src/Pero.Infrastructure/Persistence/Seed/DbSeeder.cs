using System.Globalization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Pero.Domain.Carts;
using Pero.Domain.Common;
using Pero.Domain.Identity;
using Pero.Domain.Settings;
using Pero.Domain.Shipping;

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
        // регистрацията от витрината я присвоява (Р84). Вградените са
        // системни (решение 8): екранът „Роли“ не ги преименува и не ги трие.
        foreach (var roleName in Roles.Vsichki)
        {
            if (await roleManager.RoleExistsAsync(roleName))
            {
                continue;
            }

            var created = await roleManager.CreateAsync(new AppRole(roleName) { IsSystem = true });
            if (!created.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Ролята {roleName} не беше създадена: {Describe(created)}");
            }

            logger.LogInformation("Създадена роля {Role}", roleName);
        }

        // Витринна роля като Клиент, но несистемна — показва на екрана
        // „Роли“, че собствените роли се редактират и трият (решение 8).
        if (!await roleManager.RoleExistsAsync(AffiliateRole))
        {
            var affiliate = await roleManager.CreateAsync(new AppRole(AffiliateRole)
            {
                IsSystem = false,
                Description = "Витринна роля без права в панела.",
            });

            if (!affiliate.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Ролята {AffiliateRole} не беше създадена: {Describe(affiliate)}");
            }

            logger.LogInformation("Създадена роля {Role}", AffiliateRole);
        }

        await SeedRolePoliciesAsync(context, cancellationToken);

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

        // Методите на доставка и плащане влизат ВИНАГИ: без тях checkout-ът
        // няма какво да покаже. Демо офисите следват `includeDevProfiles` —
        // те са демонстрационни данни (Р107), а в продукция ще дойдат от
        // синхронизация с куриера.
        await ShippingSeeder.SeedAsync(context, includeDevProfiles, cancellationToken);
    }

    /// <summary>Несистемната роля от сееда (решение 8).</summary>
    public const string AffiliateRole = "Афилиейт";

    /// <summary>
    /// Правата на ролите по статичната карта. Картата остава САМО източник за
    /// сееда (решение 8): проверката при заявка чете `RolePolicies` с кеш.
    /// Идемпотентно — добавя само липсващите редове, не пипа чужди: правата
    /// на несистемна роля са работа на екрана „Роли“, не на сееда.
    /// </summary>
    private static async Task SeedRolePoliciesAsync(
        PeroDbContext context,
        CancellationToken cancellationToken)
    {
        var roli = await context.Roles
            .Where(rolya => rolya.IsSystem)
            .ToDictionaryAsync(rolya => rolya.Name!, rolya => rolya.Id, cancellationToken);

        var nalichni = await context.RolePolicies
            .Select(red => new { red.RoleId, red.Policy })
            .ToListAsync(cancellationToken);

        var lipsvashti = new List<RolePolicy>();

        foreach (var (politika, imena) in Policies.RolesByPolicy)
        {
            foreach (var ime in imena)
            {
                if (!roli.TryGetValue(ime, out var roleId))
                {
                    continue;
                }

                if (nalichni.Any(red => red.RoleId == roleId && red.Policy == politika))
                {
                    continue;
                }

                lipsvashti.Add(new RolePolicy { RoleId = roleId, Policy = politika });
            }
        }

        if (lipsvashti.Count > 0)
        {
            context.RolePolicies.AddRange(lipsvashti);
            await context.SaveChangesAsync(cancellationToken);
        }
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
            // Името се извежда от имейла по същото правило като миграцията:
            // Identity вече не приема имейл за потребителско име (решение 5).
            UserName = Usernames.OtImeyl(imeyl),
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

            // Етап 11. Ставката е ДЕСЕТИЧНА ДРОБ, не проценти (Р110).
            [ShopSettingKeys.StavkaDDS] =
                VatBreakdown.StavkaPoPodrazbirane.ToString(CultureInfo.InvariantCulture),
            [ShopSettingKeys.ChasNaPriklyuchvane] =
                ShopSettingKeys.ChasNaPriklyuchvanePoPodrazbirane.ToString(CultureInfo.InvariantCulture),

            // Банковите данни са празни по подразбиране: измислен IBAN в
            // продукционна база е по-лош от липсващ, защото изглежда верен.
            [ShopSettingKeys.BankaIme] = string.Empty,
            [ShopSettingKeys.BankaIban] = string.Empty,
            [ShopSettingKeys.BankaBic] = string.Empty,
            [ShopSettingKeys.BankaPoluchatel] = string.Empty,

            // Етап 13. Празен шаблон значи „само номер, без връзка“ (Р154) —
            // по същата причина като банковите данни: адрес на куриер, с
            // когото магазинът няма договор, изглежда верен и не работи.
            [ShopSettingKeys.ShablonZaProsledyavane] = string.Empty,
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