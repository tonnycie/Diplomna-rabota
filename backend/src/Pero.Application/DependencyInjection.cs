using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Pero.Application.Audit;
using Pero.Application.Auth;
using Pero.Application.Catalog;
using Pero.Application.Media;
using Pero.Application.Seo;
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
        services.AddScoped<IBrandService, BrandService>();
        services.AddScoped<ISeriesService, SeriesService>();
        services.AddScoped<ITagService, TagService>();
        services.AddScoped<IAttributeGroupService, AttributeGroupService>();
        services.AddScoped<IAttributeService, AttributeService>();
        services.AddScoped<IProductService, ProductService>();
        services.AddScoped<IProductVariantService, ProductVariantService>();
        services.AddScoped<IProductContentService, ProductContentService>();

        // Публичното четене на каталога. Ползва `ICategoryService` за
        // наследяването на филтрите (Р37) — една реализация на правилото,
        // обща за панела и за витрината.
        services.AddScoped<ICatalogService, CatalogService>();

        // Пренасочванията пазят в себе си какво вече са записали в тази
        // заявка, значи животът им е животът на заявката.
        services.AddScoped<IRedirectWriter, RedirectWriter>();
        services.AddScoped<ISeoSettingsService, SeoSettingsService>();
        services.AddScoped<ISitemapService, SitemapService>();
        services.AddScoped<IRedirectService, RedirectService>();

        services.AddValidatorsFromAssemblyContaining<LoginRequestValidator>(ServiceLifetime.Scoped);

        return services;
    }
}
