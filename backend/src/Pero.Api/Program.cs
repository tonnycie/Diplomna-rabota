using System.Diagnostics;
using System.Text;
using Hangfire;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using Pero.Api.Filters;
using Pero.Api.Middleware;
using Pero.Api.Services;
using Pero.Application;
using Pero.Application.Common.Interfaces;
using Pero.Domain.Common;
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
    options.AddDefaultPolicy(policy => policy
        .WithOrigins(corsOrigins)
        .AllowAnyHeader()
        .AllowAnyMethod()
        .AllowCredentials());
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

// Политиките се регистрират от същата таблица, която казва кои роли ги
// удовлетворяват (Policies.RolesByPolicy). Така регистрацията и проверката
// в /api/auth/permissions не могат да се разминат.
var authorization = builder.Services.AddAuthorizationBuilder();

foreach (var (politika, roli) in Policies.RolesByPolicy)
{
    authorization.AddPolicy(politika, nastroyka => nastroyka
        .RequireAuthenticatedUser()
        .RequireRole(roli));
}

var app = builder.Build();

// Serilog стои НАД обработчика на грешки. Обратният ред (както беше до
// 1.3) го оставя да види изключението, преди обработчикът да е задал
// статуса: всяка валидационна грешка влизаше в лога като 500 с пълен стек,
// а после и втори път — вече правилно — от самия обработчик.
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
        adminPassword);
}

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
}

app.Run();