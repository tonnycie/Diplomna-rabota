using Pero.Infrastructure;
using Pero.Infrastructure.Persistence.Seed;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("PeroDb");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "Липсва връзка към базата. Сложи я с: dotnet user-secrets set \"ConnectionStrings:PeroDb\" \"...\"");
}

builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddPeroInfrastructure(connectionString);

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();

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

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

app.Run();