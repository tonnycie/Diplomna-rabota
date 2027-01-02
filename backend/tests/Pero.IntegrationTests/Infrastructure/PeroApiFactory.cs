using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Pero.Domain.Common;
using Pero.Domain.Identity;
using Pero.Infrastructure.Persistence;
using Pero.Infrastructure.Persistence.Seed;

namespace Pero.IntegrationTests.Infrastructure;

/// <summary>
/// Вдига истинското приложение в паметта: истински контролери, истински
/// Identity, истински SQL Server. Подменя се само онова, което в тест няма
/// смисъл — базата, ключът за подписване и Hangfire.
/// </summary>
public sealed class PeroApiFactory : WebApplicationFactory<global::Program>
{
    public const string Parola = "Test-Parola-123";

    public const string AdminImeyl = "admin@pero.bg";
    public const string UpravitelImeyl = "upravitel@pero.bg";
    public const string RedaktorImeyl = "redaktor@pero.bg";
    public const string IzklyuchenImeyl = "izklyuchen@pero.bg";
    public const string GreshkaImeyl = "greshka@pero.bg";

    public const string RefreshCookieIme = "pero_refresh";

    private const string PodrazbiranaVrazka =
        "Server=localhost;Database=PeroDb_Test;Trusted_Connection=True;" +
        "TrustServerCertificate=True;MultipleActiveResultSets=True";

    // Ключ само за тестове. В среда Testing user-secrets не се четат, а
    // валидацията в AddPeroInfrastructure иска поне 32 байта.
    private const string TestovKlyuch =
        "testov-klyuch-za-integracionni-testove-ne-za-produkciya-0123456789";

    private readonly SemaphoreSlim _vrata = new(1, 1);
    private bool _bazataEGotova;

    public PeroApiFactory()
    {
        // Нарочно променливи на средата, а не ConfigureAppConfiguration:
        // WebApplication.CreateBuilder чете средата веднага, докато
        // конфигурацията от фабриката пристига по-късно — след като
        // AddPeroInfrastructure вече е прочело връзката към базата.
        Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "Testing");
        Environment.SetEnvironmentVariable("ConnectionStrings__PeroDb", RazrieshiVrazka());
        Environment.SetEnvironmentVariable("Jwt__Key", TestovKlyuch);
        Environment.SetEnvironmentVariable("Hangfire__Enabled", "false");
        Environment.SetEnvironmentVariable("Sitemap__CacheMinutes", "0");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder.UseEnvironment("Testing");

    /// <summary>
    /// Клиент срещу подготвена база. Адресът е https, защото refresh
    /// бисквитката е Secure и по http не би се пазила. Бисквитките НЕ се
    /// пазят автоматично: тестовете ги подават ръчно, за да може един от тях
    /// да поднови сесия с вече използвана бисквитка.
    /// </summary>
    public async Task<HttpClient> KlientAsync()
    {
        await PodgotviBazataAsync();

        return CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false,
            HandleCookies = false,
        });
    }

    /// <summary>
    /// Клиент, който ПАЗИ бисквитките — за количката на госта (Етап 10).
    ///
    /// Отделен метод, а не превключвател на горния: там непазенето е част от
    /// предмета (един тест подновява сесия с вече използвана бисквитка), а тук
    /// пазенето е част от предмета (количката на гост оцелява между заявки
    /// точно защото браузърът носи ключа). Два различни предмета, два метода —
    /// иначе смяна на подразбирането троши едната група тестове мълчаливо.
    /// </summary>
    public async Task<HttpClient> KlientSBiskvitkiAsync()
    {
        await PodgotviBazataAsync();

        return CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false,
            HandleCookies = true,
        });
    }

    /// <summary>
    /// Работа в собствен обхват на услугите — за надничане в базата или за
    /// извикване на фонова задача направо от теста, без да минава по HTTP.
    /// </summary>
    public async Task<T> SObhvatAsync<T>(Func<IServiceProvider, Task<T>> rabota)
    {
        await PodgotviBazataAsync();

        using var obhvat = Services.CreateScope();

        return await rabota(obhvat.ServiceProvider);
    }

    public async Task SObhvatAsync(Func<IServiceProvider, Task> rabota)
    {
        await PodgotviBazataAsync();

        using var obhvat = Services.CreateScope();

        await rabota(obhvat.ServiceProvider);
    }

    /// <summary>
    /// Нов потребител с имейл, който никой друг тест не ползва. Нужен е за
    /// тестовете, които сменят парола: постоянните петима имат обща парола и
    /// всяка смяна по тях би счупила съседния тест.
    /// </summary>
    public async Task<string> SazdayVremenenAsync(string rolya = Roles.Editor, bool aktiven = true)
    {
        var imeyl = $"vremenen-{Guid.CreateVersion7():N}@pero.bg";

        await SObhvatAsync(dostavchik => SazdayAsync(dostavchik, imeyl, rolya, aktiven));

        return imeyl;
    }

    private async Task PodgotviBazataAsync()
    {
        if (_bazataEGotova)
        {
            return;
        }

        await _vrata.WaitAsync();

        try
        {
            if (_bazataEGotova)
            {
                return;
            }

            using var obhvat = Services.CreateScope();
            var dostavchik = obhvat.ServiceProvider;
            var baza = dostavchik.GetRequiredService<PeroDbContext>();

            var imeNaBazata = baza.Database.GetDbConnection().Database;

            // Предпазител. Редът по-долу изтрива базата; ако връзката по
            // погрешка сочи работната PeroDb, тя изчезва заедно с всичко в нея.
            if (!imeNaBazata.Contains("Test", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    $"Тестовата база се казва „{imeNaBazata}“ и в името ѝ няма „Test“. " +
                    "Тестовете изтриват базата си, затова отказват да пипнат тази. " +
                    "Задай ConnectionStrings:PeroDbTest в user-secrets на Pero.IntegrationTests.");
            }

            // Всяко пускане тръгва от чиста база — иначе тестовете започват да
            // зависят от реда, в който са минали предния път.
            await baza.Database.EnsureDeletedAsync();

            // Без профилите за разработка: управителят и редакторът долу се
            // създават тук, с паролата на тестовете, и биха се сблъскали с
            // техните.
            await DbSeeder.SeedAsync(dostavchik, AdminImeyl, Parola, includeDevProfiles: false);

            await SazdayAsync(dostavchik, UpravitelImeyl, Roles.Manager, aktiven: true);
            await SazdayAsync(dostavchik, RedaktorImeyl, Roles.Editor, aktiven: true);
            await SazdayAsync(dostavchik, IzklyuchenImeyl, Roles.Editor, aktiven: false);
            await SazdayAsync(dostavchik, GreshkaImeyl, Roles.Editor, aktiven: true);

            _bazataEGotova = true;
        }
        finally
        {
            _vrata.Release();
        }
    }

    private static async Task SazdayAsync(
        IServiceProvider dostavchik,
        string imeyl,
        string rolya,
        bool aktiven)
    {
        var potrebiteli = dostavchik.GetRequiredService<UserManager<AppUser>>();

        var potrebitel = new AppUser
        {
            // Като сееда: Identity вече не приема имейл за потребителско име
            // (решение 5), затова името се извежда от местната част.
            UserName = Usernames.OtImeyl(imeyl),
            Email = imeyl,
            EmailConfirmed = true,
            CreatedAt = DateTimeOffset.UtcNow,
            IsActive = aktiven,
        };

        var sazdaden = await potrebiteli.CreateAsync(potrebitel, Parola);

        if (!sazdaden.Succeeded)
        {
            throw new InvalidOperationException(
                $"Тестовият потребител {imeyl} не беше създаден: " +
                string.Join("; ", sazdaden.Errors.Select(greshka => greshka.Description)));
        }

        var prisvoena = await potrebiteli.AddToRoleAsync(potrebitel, rolya);

        if (!prisvoena.Succeeded)
        {
            throw new InvalidOperationException(
                $"Ролята {rolya} не беше присвоена на {imeyl}: " +
                string.Join("; ", prisvoena.Errors.Select(greshka => greshka.Description)));
        }
    }

    /// <summary>Вътрешен, за да може тестът на миграцията да си направи своя база.</summary>
    internal static string RazrieshiVrazka()
    {
        var konfiguraciya = new ConfigurationBuilder()
            .AddUserSecrets<PeroApiFactory>(optional: true)
            .AddEnvironmentVariables()
            .Build();

        return konfiguraciya.GetConnectionString("PeroDbTest") ?? PodrazbiranaVrazka;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _vrata.Dispose();
        }

        base.Dispose(disposing);
    }
}
