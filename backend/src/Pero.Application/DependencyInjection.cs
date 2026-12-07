using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Pero.Application.Audit;
using Pero.Application.Auth;
using Pero.Application.Catalog;
using Pero.Application.Media;
using Pero.Application.Users;

namespace Pero.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddPeroApplication(this IServiceCollection services)
    {
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IAuditService, AuditService>();
        services.AddScoped<IUserService, UserService>();
        services.AddScoped<IMediaService, MediaService>();
        services.AddScoped<ICategoryService, CategoryService>();

        services.AddValidatorsFromAssemblyContaining<LoginRequestValidator>(ServiceLifetime.Scoped);

        return services;
    }
}
