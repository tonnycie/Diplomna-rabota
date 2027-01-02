using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Pero.Application.Audit;
using Pero.Application.Auth;
using Pero.Application.Blog;
using Pero.Application.Catalog;
using Pero.Application.Media;
using Pero.Application.Seo;
using Pero.Application.Account;
using Pero.Application.Carts;
using Pero.Application.Checkout;
using Pero.Application.Email;
using Pero.Application.Exports;
using Pero.Application.Feeds;
using Pero.Application.Imports;
using Pero.Application.Orders;
using Pero.Application.Reports;

using Pero.Application.Stock;
using Pero.Application.Users;

namespace Pero.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddPeroApplication(this IServiceCollection services)
    {
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IAuditService, AuditService>();
        services.AddScoped<IUserService, UserService>();
        services.AddScoped<IAccountService, AccountService>();
        services.AddScoped<IRoleService, RoleService>();
        services.AddScoped<IMediaService, MediaService>();
        services.AddScoped<ICategoryService, CategoryService>();
        services.AddScoped<IBrandService, BrandService>();
        services.AddScoped<ISeriesService, SeriesService>();
        services.AddScoped<ITagService, TagService>();
        services.AddScoped<IAttributeGroupService, AttributeGroupService>();
        services.AddScoped<IAttributeService, AttributeService>();
        services.AddScoped<IProductService, ProductService>();

        // Без интерфейс, по същата причина като `CatalogCards` долу: вика го
        // само създаването на продукт.
        services.AddScoped<ProductCopier>();
        services.AddScoped<IProductVariantService, ProductVariantService>();
        services.AddScoped<IProductContentService, ProductContentService>();

        // „Често купувани заедно“ (Р218). Читателят е без интерфейс, като
        // `CatalogCards`: едно място за строежа на подробния запис, не точка
        // на разширение.
        services.AddScoped<BundleReader>();
        services.AddScoped<IBundleService, BundleService>();

        // Публичното четене на каталога. Ползва `ICategoryService` за
        // наследяването на филтрите (Р37) — една реализация на правилото,
        // обща за панела и за витрината.
        //
        // `CatalogCards` няма интерфейс нарочно: той не е точка на
        // разширение, а едно място за строежа на картата. Интерфейс с една
        // реализация и нито един друг повикващ е церемония.
        services.AddScoped<CatalogCards>();
        services.AddScoped<ICatalogService, CatalogService>();
        services.AddScoped<IProductPageService, ProductPageService>();
        services.AddScoped<ICartService, CartService>();
        services.AddScoped<ICheckoutOptionsService, CheckoutOptionsService>();
        services.AddScoped<IShippingAdminService, ShippingAdminService>();
        services.AddScoped<IShippingClassService, ShippingClassService>();
        services.AddScoped<Pero.Application.Taxes.ITaxService, Pero.Application.Taxes.TaxService>();

        // Поръчките (Етап 12). `ICouponService` е отделна, защото проверката
        // на купон се вика от ДВЕ места: при въвеждане на кода и пак при
        // натискане на бутона (Р134).
        services.AddScoped<IOrderService, OrderService>();
        services.AddScoped<ICouponService, CouponService>();
        services.AddScoped<ICouponAdminService, CouponAdminService>();

        // Експортът (задача „Експорт/импорт“): профилите и генераторът.
        services.AddScoped<IExportProfileService, ExportProfileService>();
        services.AddScoped<IProductExportService, ProductExportService>();

        // Импортът (Етап 2 от същата задача). Писачът и планировчикът са без
        // интерфейс като StockLedger: едно място, не точка на разширение.
        // ProductImportService се регистрира и като себе си: изпълнителят
        // ползва общата му сметка на плана.
        services.AddScoped<ImportPlanner>();
        services.AddScoped<ImportProductWriter>();
        services.AddScoped<ProductImportService>();
        services.AddScoped<IProductImportService>(dostavchik =>
            dostavchik.GetRequiredService<ProductImportService>());
        services.AddScoped<ImportRunner>();

        // Динамичните фидове (Етап 3 от същата задача).
        services.AddScoped<IFeedService, FeedService>();

        // Складът (Етап 13). Книгата е без интерфейс нарочно: тя е едно място, не
        // точка на разширение, и работи вътре в чуждата транзакция (Р206).
        services.AddScoped<StockLedger>();
        services.AddScoped<IOrderAdminService, OrderAdminService>();

        // „Анализи“ (задача „Анализи“): числата от редовете на поръчките.
        services.AddScoped<IProductReportService, ProductReportService>();
        services.AddScoped<IRevenueReportService, RevenueReportService>();
        services.AddScoped<IProfitReportService, ProfitReportService>();
        services.AddScoped<IOrderReportService, OrderReportService>();
        services.AddScoped<IVariationReportService, VariationReportService>();
        services.AddScoped<ICategoryReportService, CategoryReportService>();
        services.AddScoped<ICouponReportService, CouponReportService>();
        services.AddScoped<IReportExportService, ReportExportService>();
        services.AddScoped<IStockService, StockService>();

        // Писмата от екрана „Маркетинг“ и PDF товарителницата (задача „Поръчки“).
        services.AddScoped<IMarketingEmailService, MarketingEmailService>();
        services.AddScoped<IWaybillService, WaybillService>();

        // Блогът (задача „Блог“): панелът, магазинът и коментарите.
        services.AddScoped<IBlogPostService, BlogPostService>();
        services.AddScoped<IBlogArticleService, BlogArticleService>();
        services.AddScoped<IBlogCommentService, BlogCommentService>();
        services.AddScoped<IBlogCategoryService, BlogCategoryService>();
        services.AddScoped<IBlogTagService, BlogTagService>();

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
