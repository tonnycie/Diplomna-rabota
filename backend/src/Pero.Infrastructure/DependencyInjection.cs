using System.Text;
using Hangfire;
using Hangfire.SqlServer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Pero.Application.Checkout;
using Pero.Application.Common.Interfaces;
using Pero.Application.Feeds;
using Pero.Application.Imports;
using Pero.Domain.Common;
using Pero.Domain.Identity;
using Pero.Infrastructure.Audit;
using Pero.Infrastructure.Email;
using Pero.Infrastructure.Files;
using Pero.Infrastructure.Identity;
using Pero.Infrastructure.Jobs;
using Pero.Infrastructure.Media;
using Pero.Infrastructure.Payments;
using Pero.Infrastructure.Persistence;
using Pero.Infrastructure.Services;

namespace Pero.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddPeroInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("PeroDb");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Липсва ConnectionStrings:PeroDb. Сложи я с: dotnet user-secrets set \"ConnectionStrings:PeroDb\" \"...\"");
        }

        services.AddSingleton<IDateTime, DateTimeService>();

        // При връзка с MARS EF предупреждава при всеки запис в изрична транзакция,
        // че няма точки за връщане. Нашите транзакции се връщат цели или никак,
        // значи точки не им трябват, а дневникът би се напълнил с това.
        services.AddDbContext<PeroDbContext>(options => options
            .UseSqlServer(connectionString)
            .ConfigureWarnings(preduprezhdeniya =>
                preduprezhdeniya.Ignore(SqlServerEventId.SavepointsDisabledBecauseOfMARS)));

        services.AddScoped<IPeroDbContext>(provider => provider.GetRequiredService<PeroDbContext>());

        // Раздава поредните номера на поръчките (Р124). Живее тук, а не в
        // Application, защото единственият верен начин минава през суров SQL
        // с `OUTPUT` — знание за базата, не за приложението.
        services.AddScoped<IOrderNumbers, OrderNumbers>();

        // Доставчиците на токени на Identity (потвърждаване на имейл, нулиране на
        // парола) подписват токените с Data Protection. AddIdentityCore не го вдига.
        services.AddDataProtection();

        services.AddIdentityCore<AppUser>(options =>
            {
                options.Password.RequiredLength = 10;
                options.Password.RequireDigit = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireNonAlphanumeric = true;

                options.User.RequireUniqueEmail = true;

                // Истинско потребителско име (задача „Потребители“, решение
                // 5): малки латински букви, цифри и ._- , без @ — входът
                // различава име от имейл точно по този знак. Дължината 3–30
                // е в нашите валидатори; Identity пази само знаците.
                options.User.AllowedUserNameCharacters = Usernames.PozvoleniZnatsi;

                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);

                // Потвърждението на имейл минава през СВОЯ доставчик (Етап 9):
                // то чака човек да отвори пощата си, а токените по
                // подразбиране живеят колкото нулирането на парола — час.
                // Задава се тук, за да го ползват `GenerateEmailConfirmation`
                // и `ConfirmEmail` наготово: услугата не бива да знае името му.
                options.Tokens.EmailConfirmationTokenProvider =
                    SecurityDefaults.EmailConfirmationTokenProvider;
            })
            .AddRoles<AppRole>()
            .AddEntityFrameworkStores<PeroDbContext>()
            .AddErrorDescriber<PeroIdentityErrorDescriber>()
            .AddDefaultTokenProviders()
            .AddTokenProvider<InviteTokenProvider>(SecurityDefaults.InviteTokenProvider)
            .AddTokenProvider<ConfirmEmailTokenProvider>(
                SecurityDefaults.EmailConfirmationTokenProvider);

        // Токените за нулиране живеят кратко: връзката стои в пощенска кутия.
        // По подразбиране Identity им дава цял ден.
        services.Configure<DataProtectionTokenProviderOptions>(options =>
            options.TokenLifespan = SecurityDefaults.PasswordResetTokenLifespan);

        // Приложението не тръгва без ключ за подписване. По-добре ясна грешка
        // при стартиране, отколкото токени, подписани с празен низ.
        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .Validate(
                options => !string.IsNullOrWhiteSpace(options.Key)
                    && Encoding.UTF8.GetByteCount(options.Key) >= 32,
                "Jwt:Key липсва или е по-кратък от 32 байта. Сложи го в user-secrets.")
            .ValidateOnStart();

        services.AddSingleton<IJwtTokenService, JwtTokenService>();

        // Картата роля→политики от базата, с кеш (решение 8). Scoped, защото
        // чете през DbContext-а на заявката; самият кеш е общият IMemoryCache.
        services.AddScoped<IRolePolicyStore, RolePolicyStore>();
        services.AddMemoryCache();

        // Дневникът пише през DbContext-а на заявката, значи е scoped.
        services.AddScoped<IAuditLog, AuditLogWriter>();

        services.AddOptions<EmailOptions>()
            .Bind(configuration.GetSection(EmailOptions.SectionName))
            .Validate(
                options => options.MaxAttempts > 0 && options.BatchSize > 0,
                "Email:MaxAttempts и Email:BatchSize трябва да са положителни.")
            .ValidateOnStart();

        services.AddOptions<AppUrlOptions>()
            .Bind(configuration.GetSection(AppUrlOptions.SectionName))
            .Validate(
                options => Uri.TryCreate(options.AdminBase, UriKind.Absolute, out _),
                "Urls:AdminBase трябва да е пълен адрес.")
            .ValidateOnStart();

        services.AddSingleton<IAppUrls, AppUrls>();

        services.AddScoped<IEmailQueue, EmailQueue>();

        // Доставчикът няма състояние и не зависи от заявката — singleton.
        // SMTP вариантът влиза в Етап 23 и сменя само този ред.
        services.AddSingleton<IEmailSender, FileEmailSender>();

        services.AddPeroFileStorage(configuration);

        // Също без състояние: всяка операция се прави върху подадения поток и
        // не оставя нищо след себе си. Границите на ImageMagick се задават
        // еднократно в статичния конструктор на класа.
        services.AddSingleton<IImageProcessor, MagickImageProcessor>();

        services.AddScoped<SendPendingEmailsJob>();

        // Задачата се регистрира винаги — тя иска само базата, не Hangfire.
        services.AddScoped<HealthPingJob>();

        // Почистването на изтеклите гост-колички (Етап 10, Р100).
        services.AddScoped<CleanUpExpiredCartsJob>();

        // Дневното напомняне за ниска наличност (Етап 13, Ф2.2).
        services.AddScoped<LowStockNoticeJob>();

        // Публикуването на насрочените продукти (Р225).
        services.AddScoped<PublishScheduledProductsJob>();

        // И на насрочените статии (задача „Блог“).
        services.AddScoped<PublishScheduledBlogPostsJob>();

        // Импортът (задача „Експорт/импорт“): тегличът на снимки със свой
        // HttpClient с кратък таймаут — едно бавно чуждо CDN не бива да държи
        // импорта с часове. Опашката зависи от Hangfire и се избира долу.
        services.AddHttpClient(HttpImportImageDownloader.ClientName, klient =>
        {
            klient.Timeout = TimeSpan.FromSeconds(30);
            klient.DefaultRequestHeaders.UserAgent.ParseAdd("PeroImport/1.0");
        });

        services.AddSingleton<IImportImageDownloader, HttpImportImageDownloader>();
        services.AddScoped<ImportJob>();

        // Фидовете (Етап 3): генерирането по график.
        services.AddScoped<GenerateFeedsJob>();

        services.AddSingleton<IImportQueue>(dostavchik =>
            configuration.GetValue("Hangfire:Enabled", true)
                ? new HangfireImportQueue()
                : new NullImportQueue());

        // Плащанията (Етап 11, Р120). Три реализации на един интерфейс:
        // всяка казва сама кой код обслужва, значи добавянето на четвърта не
        // пипа нито един от тримата. Stripe би влязъл точно тук.
        //
        // Без състояние — затова Singleton, като хранилището за медия.
        services.AddSingleton<IPaymentProvider, CashOnDeliveryProvider>();
        services.AddSingleton<IPaymentProvider, BankTransferProvider>();
        services.AddSingleton<IPaymentProvider, SimulatedCardProvider>();

        // Hangfire зад флаг. Интеграционните тестове го изключват с
        // Hangfire:Enabled=false: иначе при всяко вдигане на приложението в
        // тест се създава схемата hangfire и се пускат работници, които
        // започват да четат опашки от базата.
        if (!configuration.GetValue("Hangfire:Enabled", true))
        {
            return services;
        }

        // Таблиците на Hangfire живеят в отделна схема, за да не се смесват с
        // домейна. Създават се сами при първо стартиране.
        services.AddHangfire(hangfire => hangfire
            .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
            .UseSimpleAssemblyNameTypeSerializer()
            .UseRecommendedSerializerSettings()
            .UseSqlServerStorage(connectionString, new SqlServerStorageOptions
            {
                SchemaName = "hangfire",
                PrepareSchemaIfNecessary = true,
                QueuePollInterval = TimeSpan.FromSeconds(15),
                SlidingInvisibilityTimeout = TimeSpan.FromMinutes(5),
                CommandBatchMaxTimeout = TimeSpan.FromMinutes(5),
                UseRecommendedIsolationLevel = true,
                DisableGlobalLocks = true,
            }));

        services.AddHangfireServer(options =>
        {
            options.WorkerCount = Math.Min(Environment.ProcessorCount * 2, 10);

            // Отделни опашки: бавните фийдове да не бавят имейлите.
            options.Queues = ["default", "emails", "feeds"];
        });

        return services;
    }

    /// <summary>
    /// Двете папки за файлове: снимките и документите към поръчките (Р182).
    ///
    /// Отделен метод, за да може тестът да провери настройките с истинската
    /// регистрация, без да вдига цялото приложение и база.
    /// </summary>
    public static IServiceCollection AddPeroFileStorage(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddOptions<MediaStorageOptions>()
            .Bind(configuration.GetSection(MediaStorageOptions.SectionName))
            .Validate(
                options => !string.IsNullOrWhiteSpace(options.Root),
                "Media:Root не бива да е празен.")
            .ValidateOnStart();

        services.AddOptions<OrderDocumentStorageOptions>()
            .Bind(configuration.GetSection(OrderDocumentStorageOptions.SectionName))
            .ValidateOnStart();

        // Празният път и застъпването ги пази един клас: вторият въпрос няма
        // смисъл, преди първият да е минал.
        services.AddSingleton<
            IValidateOptions<OrderDocumentStorageOptions>,
            SeparateFoldersValidator>();

        services.AddOptions<ImportStorageOptions>()
            .Bind(configuration.GetSection(ImportStorageOptions.SectionName))
            .Validate(
                options => !string.IsNullOrWhiteSpace(options.Root),
                "Imports:Root не бива да е празен.")
            .ValidateOnStart();

        services.AddOptions<FeedStorageOptions>()
            .Bind(configuration.GetSection(FeedStorageOptions.SectionName))
            .Validate(
                options => !string.IsNullOrWhiteSpace(options.Root),
                "Feeds:Root не бива да е празен.")
            .ValidateOnStart();

        // Без състояние и без зависимост от заявката — singleton, както
        // доставчика на имейли. Облачната реализация, ако дойде, сменя само
        // тези редове.
        services.AddSingleton<IMediaStorage, FileMediaStorage>();
        services.AddSingleton<IOrderDocumentStorage, FileOrderDocumentStorage>();
        services.AddSingleton<IImportFileStorage, FileImportFileStorage>();
        services.AddSingleton<IFeedFileStorage, FileFeedStorage>();

        return services;
    }
}