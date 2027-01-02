using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Text;
using System.Threading.RateLimiting;
using Hangfire;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using Pero.Api.Filters;
using Pero.Api.Middleware;
using Pero.Api.Options;
using Pero.Api.Services;
using Pero.Application;
using Pero.Application.Common.Interfaces;
using Pero.Application.Seo;
using Pero.Domain.Common;
using Pero.Domain.Media;
using Pero.Infrastructure;
using Pero.Infrastructure.Identity;
using Pero.Infrastructure.Jobs;
using Pero.Infrastructure.Persistence;
using Pero.Infrastructure.Persistence.Seed;
using Serilog;
using Pero.Api.Seo;
using System.Text.Encodings.Web;
using System.Text.Unicode;

var builder = WebApplication.CreateBuilder(args);

// Средата „Testing“ е на интеграционните тестове: там клиентът говори с
// приложението в паметта, без TLS, и user-secrets не се четат.
var eTestova = builder.Environment.IsEnvironment("Testing");

// Hangfire зад флаг — тестовете го изключват.
var hangfireVklyuchen = builder.Configuration.GetValue("Hangfire:Enabled", true);

builder.Logging.ClearProviders();
builder.Services.AddSerilog((services, loggerConfiguration) => loggerConfiguration
    .ReadFrom.Configuration(builder.Configuration)
    .ReadFrom.Services(services)
    .Enrich.FromLogContext());

builder.Services.AddControllersWithViews(options => options.Filters.Add<ValidationFilter>());
// Кирилицата се допуска изрично, за да не се утроява размерът на всеки
// български текст. Ъгловите скоби, кавичките и амперсандът продължават да
// се екранират, тоест защитата срещу вмъкване остава.
builder.Services.AddSingleton<HtmlEncoder>(
    HtmlEncoder.Create(UnicodeRanges.BasicLatin, UnicodeRanges.Cyrillic));

// Таванът на multipart. Подразбирането на ASP.NET Core е 128 MB — четири
// пъти повече от най-голямото, което медийната библиотека приема, и всеки
// такъв байт минава през диска, преди контролерът да види файла.
builder.Services.Configure<FormOptions>(options =>
{
    options.MultipartBodyLengthLimit = MediaLimits.MaxFileBytes;

    // Качването приема точно по един файл, затова и останалите тавани се
    // свиват: подразбиранията са щедри към форми с десетки полета.
    options.ValueCountLimit = 8;
    options.MultipartHeadersLengthLimit = 8 * 1024;
});

builder.Services.Configure<ApiBehaviorOptions>(options =>
{
    // Грешките от самото свързване на модела (счупен JSON, грешен тип) да
    // излизат в същия формат като всички останали.
    options.InvalidModelStateResponseFactory = context =>
    {
        var errors = context.ModelState
            .Where(entry => entry.Value is not null && entry.Value.Errors.Count > 0)
            .ToDictionary(
                entry => entry.Key,
                entry => entry.Value!.Errors.Select(error => error.ErrorMessage).ToArray());

        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "Данните не са валидни.",
            Instance = $"{context.HttpContext.Request.Method} {context.HttpContext.Request.Path}",
        };

        problem.Extensions["code"] = "validation_failed";
        problem.Extensions["errors"] = errors;
        problem.Extensions["traceId"] = Activity.Current?.Id ?? context.HttpContext.TraceIdentifier;

        return new ObjectResult(problem) { StatusCode = StatusCodes.Status400BadRequest };
    };
});

builder.Services.AddOpenApi(options =>
{
    // Вграденият генератор не знае за JWT — схемата се добавя ръчно, иначе
    // Swagger UI няма бутон „Authorize“.
    options.AddDocumentTransformer((document, context, cancellationToken) =>
    {
        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();

        document.Components.SecuritySchemes["Bearer"] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            In = ParameterLocation.Header,
            Description = "Сложи само токена — Swagger UI сам добавя „Bearer “.",
        };

        document.Security ??= new List<OpenApiSecurityRequirement>();
        document.Security.Add(new OpenApiSecurityRequirement
        {
            [new OpenApiSecuritySchemeReference("Bearer", document)] = new List<string>(),
        });

        return Task.CompletedTask;
    });
});

builder.Services.AddHttpContextAccessor();

var corsOrigins = builder.Configuration.GetSection("Cors:Origins").Get<string[]>() ?? [];

builder.Services.AddCors(options =>
{
    // Изнесените заглавки: без тях браузърът не дава на панела името на
    // свалания файл и броя редове, когато панелът и API-то са на различни адреси.
    options.AddDefaultPolicy(policy => policy
        .WithOrigins(corsOrigins)
        .AllowAnyHeader()
        .AllowAnyMethod()
        .AllowCredentials()
        .WithExposedHeaders("Content-Disposition", "X-Export-Rows", "X-Export-Products"));
});

builder.Services.AddProblemDetails(options =>
{
    options.CustomizeProblemDetails = context =>
    {
        context.ProblemDetails.Instance =
            $"{context.HttpContext.Request.Method} {context.HttpContext.Request.Path}";

        context.ProblemDetails.Extensions["traceId"] =
            Activity.Current?.Id ?? context.HttpContext.TraceIdentifier;
    };
});

builder.Services.AddExceptionHandler<PeroExceptionHandler>();

builder.Services.AddPeroApplication();
builder.Services.AddPeroInfrastructure(builder.Configuration);

builder.Services.AddScoped<ICurrentUser, CurrentUserService>();
builder.Services.AddScoped<SeoPageFactory>();

builder.Services.AddHealthChecks()
    .AddDbContextCheck<PeroDbContext>("baza");

var jwt = builder.Configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>()
    ?? throw new InvalidOperationException("Липсва секция Jwt в конфигурацията.");

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;

        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwt.Issuer,
            ValidateAudience = true,
            ValidAudience = jwt.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            NameClaimType = "sub",
            RoleClaimType = "role",
        };
    });

// Политиките се оценяват срещу картата роля→политики ОТ БАЗАТА, с кеш
// (решение 8): така нова роля от екрана „Роли“ получава права без промяна по
// кода. Статичната Policies.RolesByPolicy остана само като източник за
// сееда. /api/auth/permissions минава през същия handler и не може да се
// размине с [Authorize].
var authorization = builder.Services.AddAuthorizationBuilder();

foreach (var politika in Policies.All)
{
    authorization.AddPolicy(politika, nastroyka => nastroyka
        .RequireAuthenticatedUser()
        .AddRequirements(new RolePolicyRequirement(politika)));
}

// Scoped, защото чете базата през DbContext-а на заявката.
builder.Services.AddScoped<IAuthorizationHandler, RolePolicyHandler>();

// Kartata na sayta se pazi v pametta za chas (SitemapOptions.CacheMinutes).
// Nastroykata e nula v testovete: test, koyto sazdade produkt i vednaga
// poiska kartata, inak shteshe da polucha kopie ot predishniya test.
builder.Services.AddMemoryCache();
builder.Services.Configure<SitemapOptions>(
    builder.Configuration.GetSection(SitemapOptions.SectionName));

var ogranicheniya = builder.Configuration.GetSection(RateLimitOptions.SectionName)
    .Get<RateLimitOptions>() ?? new RateLimitOptions();

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    options.OnRejected = async (context, cancellationToken) =>
    {
        // Отказът отива в лога с адреса: без него редът казва „някой удари
        // входа“ и с това свършва. В дневника нарочно не влиза — там пише
        // кой какво е направил, а тук именно нищо не е станало, и всеки
        // отказан опит би бил покана дневникът да се напълни с шум.
        context.HttpContext.RequestServices
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("Pero.RateLimit")
            .LogWarning(
                "ogranichena_chestota {Metod} {Pat} ot {Adres}",
                context.HttpContext.Request.Method,
                context.HttpContext.Request.Path.Value,
                context.HttpContext.Connection.RemoteIpAddress?.ToString() ?? "bez-adres");

        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var sled))
        {
            context.HttpContext.Response.Headers.RetryAfter =
                ((int)sled.TotalSeconds).ToString(CultureInfo.InvariantCulture);
        }

        // Същият формат като всяка друга грешка: клиентът има един път за
        // четене на отказите, а не отделен за този.
        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status429TooManyRequests,
            Title = "Прекалено много опити. Опитай пак по-късно.",
            Instance = $"{context.HttpContext.Request.Method} {context.HttpContext.Request.Path}",
        };

        problem.Extensions["code"] = "too_many_requests";
        problem.Extensions["traceId"] =
            Activity.Current?.Id ?? context.HttpContext.TraceIdentifier;

        context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        context.HttpContext.Response.ContentType = "application/problem+json; charset=utf-8";

        await context.HttpContext.Response.WriteAsJsonAsync(problem, cancellationToken);
    };

    options.AddPolicy(
        RateLimits.Login,
        context => Dyal(context, ogranicheniya, ogranicheniya.Login));

    options.AddPolicy(
        RateLimits.PasswordReset,
        context => Dyal(context, ogranicheniya, ogranicheniya.PasswordReset));

    options.AddPolicy(
        RateLimits.Token,
        context => Dyal(context, ogranicheniya, ogranicheniya.Token));

    options.AddPolicy(
        RateLimits.Register,
        context => Dyal(context, ogranicheniya, ogranicheniya.Register));

    options.AddPolicy(
        RateLimits.Comment,
        context => Dyal(context, ogranicheniya, ogranicheniya.Comment));
});

var app = builder.Build();

// Serilog стои НАД обработчика на грешки. Обратният ред (както беше до
// 1.3) го оставя да види изключението, преди обработчикът да е задал
// статуса: всяка валидационна грешка влизаше в лога като 500 с пълен стек,
// а после и втори път — вече правилно — от самия обработчик.
// Само в средата „Testing“: TestServer няма сокет, значи няма адрес на
// връзката, а дялът на ограничението е точно по адрес. Без адрес целият
// набор тестове влиза в един дял и десетият вход го изчерпва. Затова всяка
// заявка получава свой случаен адрес, освен когато тестът подаде свой — и
// точно това прави самото ограничение проверимо.
if (eTestova)
{
    app.Use(async (context, next) =>
    {
        var podaden = context.Request.Headers[RateLimits.TestIpHeader].FirstOrDefault();

        context.Connection.RemoteIpAddress = IPAddress.TryParse(podaden, out var adres)
            ? adres
            : SluchaenAdres();

        await next();
    });
}

app.UseSerilogRequestLogging();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseCors();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();

    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/openapi/v1.json", "Перо API v1");
        options.RoutePrefix = "swagger";
        options.DocumentTitle = "Перо — API";
    });
}

// Нарочна грешка, за да се провери обработчикът. Нужна е и в тестовете — там
// се проверява, че отговорът е ProblemDetails, а не stack trace.
if (app.Environment.IsDevelopment() || eTestova)
{
    app.MapGet("/dev/boom", void () =>
        throw new InvalidOperationException("Нарочна грешка за проверка на обработчика."));
}

// Без TLS в тестовете: пренасочването към https би върнало 307 на всяка заявка
// на клиента, който работи в паметта.
if (!app.Environment.IsDevelopment() && !eTestova)
{
    app.UseHttpsRedirection();
}

// Сеедът иска парола от user-secrets, а те се четат само в Development.
// В Testing базата се подготвя от PeroApiFactory.
if (app.Environment.IsDevelopment())
{
    var adminPassword = app.Configuration["Seed:AdminPassword"];
    if (string.IsNullOrWhiteSpace(adminPassword))
    {
        throw new InvalidOperationException("Липсва Seed:AdminPassword в user-secrets.");
    }

    using var scope = app.Services.CreateScope();
    await DbSeeder.SeedAsync(
        scope.ServiceProvider,
        app.Configuration["Seed:AdminEmail"] ?? "admin@pero.bg",
        adminPassword,
        includeDevProfiles: true);

    // Демонстрационният каталог (Етап 7): петдесетина продукта, с които
    // витрината има какво да покаже — филтри с броячи, подредба по цена,
    // „Зареди още“. Включва се с `Seed:DemoCatalog=true` и се прави веднъж:
    // сеедът проверява своята коренна категория и излиза, ако я има.
    //
    // Отделен флаг, а не „в Development винаги“: работната база е и базата,
    // в която скриптовете от `tools/` проверяват етапите, а петдесет чужди
    // продукта там правят броячите им неразбираеми.
    if (app.Configuration.GetValue("Seed:DemoCatalog", false))
    {
        await DemoKatalogSeeder.SeedAsync(
            scope.ServiceProvider.GetRequiredService<PeroDbContext>(),
            app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("DemoKatalog"));
    }
}

// Пренасочванията стоят ПРЕДИ избора на крайна точка: старият адрес няма
// своя точка и би стигнал до 404. След `UseStatusCodePages` е нарочно — 301 не е
// грешка и не бива да минава през страницата за грешки.
app.UseMiddleware<UrlRedirectMiddleware>();

// Културата на заявката е българска (Етап 8.6). Razor изгледите форматират
// числа с ТЕКУЩАТА култура: без този ред цената излиза „100.00 €“ вместо
// „100,00 €“, а голяма сума — „1,234.56“ вместо „1 234,56“. Магазинът е
// български и показва български числа.
//
// JSON-ът НЕ се влияе: `System.Text.Json` пише числа по спецификация, с
// точка и без разделители, каквато и култура да е нагласена. Тоест React
// получава същото, а форматирането там си е негова работа (`Intl`).
//
// `InvariantGlobalization = false` в проектния файл е условието това изобщо
// да работи — затова и не бива да се пипа (същата настройка пази и
// сравнението на кирилица в търсенето).
var balgarski = new CultureInfo("bg-BG");

app.UseRequestLocalization(new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture(balgarski),
    SupportedCultures = [balgarski],
    SupportedUICultures = [balgarski],
});

// UseRouting изрично: политиките живеят на крайните точки, значи
// ограничителят трябва да стои след избора на точка, за да знае коя
// политика важи. Преди удостоверяването е нарочно — отказаната заявка не
// бива да хаби проверка на подпис и обръщение към базата.
app.UseRouting();
app.UseRateLimiter();

app.UseAuthentication();
app.UseAuthorization();

if (hangfireVklyuchen)
{
    app.UseHangfireDashboard("/hangfire", new DashboardOptions
    {
        DashboardTitle = "Перо — фонови задачи",
        Authorization = [new HangfireAdminFilter()],
    });
}

app.MapControllers();

app.MapHealthChecks("/health", new HealthCheckOptions
{
    ResponseWriter = async (context, report) =>
    {
        context.Response.ContentType = "application/json; charset=utf-8";

        await context.Response.WriteAsJsonAsync(new
        {
            status = report.Status.ToString(),
            version = typeof(Program).Assembly.GetName().Version?.ToString() ?? "0.0.0",
            durationMs = Math.Round(report.TotalDuration.TotalMilliseconds, 1),
            checks = report.Entries.Select(entry => new
            {
                name = entry.Key,
                status = entry.Value.Status.ToString(),
            }),
        });
    },
});

// Повтаряща се задача, за да има какво да се види в панела и да се докаже, че
// работникът наистина върви.
if (hangfireVklyuchen)
{
    var zadachi = app.Services.GetRequiredService<IRecurringJobManager>();

    zadachi.AddOrUpdate<HealthPingJob>(
        "proverka-na-bazata",
        job => job.RunAsync(CancellationToken.None),
        Cron.Hourly);

    // На минута: забравена парола, която чака пет, е безполезна.
    zadachi.AddOrUpdate<SendPendingEmailsJob>(
        "izprashtane-na-imeyli",
        job => job.RunAsync(CancellationToken.None),
        Cron.Minutely);

    // Веднъж дневно, в 3:40 през нощта: количка, изтекла преди час, не вреди
    // на никого, а час без минути е часът, в който вървят и всички чужди
    // задачи. Количките на влезли клиенти задачата НЕ пипа (Р100).
    zadachi.AddOrUpdate<CleanUpExpiredCartsJob>(
        "pochistvane-na-kolichki",
        job => job.RunAsync(CancellationToken.None),
        "40 3 * * *");

    // В 7:20 сутринта: напомняне, което пристига нощем, се чете заедно с
    // нощната поща и се пропуска; пристигнало по обяд, то вече е закъсняло с
    // една сутрин поръчки. Задачата сама пази да не прати второ писмо в
    // същия ден, ако някой я пусне ръчно от таблото на Hangfire.
    zadachi.AddOrUpdate<LowStockNoticeJob>(
        "napomnyane-za-niska-nalichnost",
        job => job.RunAsync(CancellationToken.None),
        "20 7 * * *");

    // На минута: „Насрочено за 18:00“ значи 18:00, а не „някъде довечера“
    // (Р225). Самата логика е в ProductService и тестовете я викат направо.
    zadachi.AddOrUpdate<PublishScheduledProductsJob>(
        "publikuvane-na-nasrocheni",
        job => job.RunAsync(CancellationToken.None),
        Cron.Minutely);

    // И статиите от блога, по същата причина (задача „Блог“). Логиката е в
    // BlogPostService — тестовете я викат направо.
    zadachi.AddOrUpdate<PublishScheduledBlogPostsJob>(
        "publikuvane-na-nasrocheni-statii",
        job => job.RunAsync(CancellationToken.None),
        Cron.Minutely);

    // На минута: задачата сама вижда кой фид е узрял по интервала си
    // (30 мин … седмично) и пише файла му с атомарна подмяна; пак тя чисти
    // лога на тегленията (90 дни).
    zadachi.AddOrUpdate<GenerateFeedsJob>(
        "generirane-na-fidove",
        job => job.RunAsync(CancellationToken.None),
        Cron.Minutely);
}

app.Run();

// Дялът, в който попада заявката: по адрес на връзката. Общ дял би значел,
// че един нападател изключва входа за всички — отказ на услуга, подарен от
// самата защита.
static RateLimitPartition<string> Dyal(
    HttpContext context,
    RateLimitOptions nastroyki,
    RateLimitRule pravilo)
{
    if (!nastroyki.Enabled)
    {
        return RateLimitPartition.GetNoLimiter("izklyucheno");
    }

    // Kestrel винаги задава адрес. Липсата му е нещо необичайно и тогава
    // заявките влизат в общ дял — по-добре наказан непознат, отколкото
    // отворена врата.
    var klyuch = context.Connection.RemoteIpAddress?.ToString() ?? "bez-adres";

    // Фиксиран прозорец, не плъзгащ: на границата му може да се събере
    // двоен залп, но същинската атака по една парола се спира от
    // заключването на Identity. Тук се пази от обхождане, а за него е
    // достатъчно.
    return RateLimitPartition.GetFixedWindowLimiter(klyuch, _ => new FixedWindowRateLimiterOptions
    {
        PermitLimit = pravilo.PermitLimit,
        Window = pravilo.Window,

        // Нула: отказвай веднага. Чакащата опашка само държи връзки
        // отворени и върши работата на нападателя.
        QueueLimit = 0,
    });
}

// Случаен адрес за една заявка в тестовете.
static IPAddress SluchaenAdres()
{
    var baytove = new byte[4];
    Random.Shared.NextBytes(baytove);

    return new IPAddress(baytove);
}