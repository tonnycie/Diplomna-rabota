using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pero.Application.Common.Interfaces;
using Pero.Domain.Identity;
using Pero.Infrastructure.Persistence;
using Pero.Infrastructure.Services;

namespace Pero.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddPeroInfrastructure(
        this IServiceCollection services,
        string connectionString)
    {
        services.AddSingleton<IDateTime, DateTimeService>();

        services.AddDbContext<PeroDbContext>(options => options.UseSqlServer(connectionString));

        services.AddScoped<IPeroDbContext>(provider => provider.GetRequiredService<PeroDbContext>());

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

                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            })
            .AddRoles<AppRole>()
            .AddEntityFrameworkStores<PeroDbContext>()
            .AddDefaultTokenProviders();

        return services;
    }
}