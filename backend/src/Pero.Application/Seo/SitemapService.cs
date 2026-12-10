using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Pero.Application.Common.Interfaces;
using Pero.Application.Common.Models;
using Pero.Domain.Catalog;
using Pero.Domain.Seo;

namespace Pero.Application.Seo;

/// <summary>
/// Картата на сайта (Р52). В картата влиза само онова, което витрината
/// сервира на всекиго: публикуван продукт, активна категория, марка, серия и
/// таг с адрес. Чернова в картата е обещание към търсачката, което страницата
/// после не изпълнява.
/// </summary>
public class SitemapService : ISitemapService
{
    private readonly IPeroDbContext _context;
    private readonly ISeoSettingsService _nastroyki;
    private readonly IMemoryCache _kesh;
    private readonly SitemapOptions _opcii;

    public SitemapService(
        IPeroDbContext context,
        ISeoSettingsService nastroyki,
        IMemoryCache kesh,
        IOptions<SitemapOptions> opcii)
    {
        _context = context;
        _nastroyki = nastroyki;
        _kesh = kesh;
        _opcii = opcii.Value;
    }

    public async Task<string> IndexAsync(
        string zapasenProizhod,
        CancellationToken cancellationToken = default)
    {
        var proizhod = await ProizhodAsync(zapasenProizhod, cancellationToken);

        return await KeshiraiAsync($"sitemap:index:{proizhod}", async () =>
        {
            var chasti = new List<SitemapEntry>();

            // Индексът минава по редовете на всяка част, вместо да пита базата
            // само за броя и за последната промяна. Струва същото, колкото
            // самите части, и кешът е онова, което прави картата евтина; при
            // каталог от стотици хиляди адреса сметката се мести в SQL.
            foreach (var chast in SitemapSections.All)
            {
                var redove = await RedoveAsync(chast, cancellationToken);

                if (redove.Count == 0)
                {
                    continue;
                }

                chasti.Add(new SitemapEntry(
                    SitemapSections.Pat(chast),
                    redove.Max(red => red.LastModified)));
            }

            return SitemapXml.Index(proizhod, chasti);
        });
    }

    public async Task<Result<string>> ChastAsync(
        string chast,
        string zapasenProizhod,
        CancellationToken cancellationToken = default)
    {
        if (!SitemapSections.Poznata(chast))
        {
            return Result<string>.Failure(
                "seo.unknown_sitemap_section",
                $"Няма такава част от картата: „{chast}“.");
        }

        var proizhod = await ProizhodAsync(zapasenProizhod, cancellationToken);

        var xml = await KeshiraiAsync(
            $"sitemap:{chast}:{proizhod}",
            async () => SitemapXml.Urlset(
                proizhod,
                await RedoveAsync(chast, cancellationToken)));

        return Result<string>.Success(xml);
    }

    // --- Помощници --------------------------------------------------------

    /// <summary>
    /// Проекцията, от която се сглобява адресът. Подредбата стои вътре във
    /// всяко запитване, а не върху проекцията: EF не може да преведе четене на
    /// член от проекция, направена с конструктор, и пада при `OrderBy` отвън.
    /// Записите на различните видове
    /// нямат общ вид в базата, затова всички минават през един ред с незапълнени
    /// полета: тагът носи вид, серията носи марка, останалите нито едно.
    /// </summary>
    private sealed record SitemapRed(
        string Slug,
        string? BrandSlug,
        TagKind? Kind,
        DateTimeOffset? UpdatedAt,
        DateTimeOffset CreatedAt);

    private async Task<string> ProizhodAsync(
        string zapasenProizhod,
        CancellationToken cancellationToken)
    {
        var nastroyki = await _nastroyki.GetAsync(cancellationToken);

        var proizhod = string.IsNullOrWhiteSpace(nastroyki.Site.CanonicalOrigin)
            ? zapasenProizhod
            : nastroyki.Site.CanonicalOrigin;

        return proizhod.TrimEnd('/');
    }

    private async Task<string> KeshiraiAsync(string klyuch, Func<Task<string>> rabota)
    {
        if (_opcii.CacheMinutes <= 0)
        {
            return await rabota();
        }

        if (_kesh.TryGetValue(klyuch, out string? gotovo) && gotovo is not null)
        {
            return gotovo;
        }

        var xml = await rabota();

        _kesh.Set(klyuch, xml, TimeSpan.FromMinutes(_opcii.CacheMinutes));

        return xml;
    }

    private async Task<List<SitemapEntry>> RedoveAsync(
        string chast,
        CancellationToken cancellationToken)
    {
        if (string.Equals(chast, SitemapSections.Pages, StringComparison.Ordinal))
        {
            return StatichniRedove();
        }

        var redove = await Zapitvane(chast)
            .Take(SitemapXml.TavanNaChast)
            .ToListAsync(cancellationToken);

        return redove
            .Select(red => new { Pat = Pat(chast, red), Red = red })
            .Where(dvoyka => dvoyka.Pat is not null)
            .Select(dvoyka => new SitemapEntry(
                dvoyka.Pat!,
                dvoyka.Red.UpdatedAt ?? dvoyka.Red.CreatedAt))
            .ToList();
    }

    /// <summary>
    /// Страниците без запис в базата. Началната е единствената в Етап 6:
    /// блогът идва в Етап 15, а служебните страници нямат работа в картата.
    /// Без `lastmod` — дата, която не знаем, е по-лоша от липсваща.
    /// </summary>
    private static List<SitemapEntry> StatichniRedove() => [new SitemapEntry("/", null)];

    private IQueryable<SitemapRed> Zapitvane(string chast) => chast switch
    {
        SitemapSections.Categories => _context.Categories
            .AsNoTracking()
            .Where(red => red.IsActive)
            .OrderBy(red => red.Slug)
            .Select(red => new SitemapRed(red.Slug, null, null, red.UpdatedAt, red.CreatedAt)),

        SitemapSections.Products => _context.Products
            .AsNoTracking()
            .Where(red => red.Status == ProductStatus.Published)
            .OrderBy(red => red.Slug)
            .Select(red => new SitemapRed(red.Slug, null, null, red.UpdatedAt, red.CreatedAt)),

        SitemapSections.Brands => _context.Brands
            .AsNoTracking()
            .Where(red => red.IsActive)
            .OrderBy(red => red.Slug)
            .Select(red => new SitemapRed(red.Slug, null, null, red.UpdatedAt, red.CreatedAt)),

        // Серия на скрита марка няма адрес: адресът ѝ съдържа адреса на
        // марката (Р: `PublicPaths.Series`), тъй че страницата ѝ не се сервира.
        SitemapSections.Series => _context.ProductSeries
            .AsNoTracking()
            .Where(red => red.IsActive && red.Brand != null && red.Brand.IsActive)
            .OrderBy(red => red.Slug)
            .Select(red => new SitemapRed(
                red.Slug,
                red.Brand!.Slug,
                null,
                red.UpdatedAt,
                red.CreatedAt)),

        // Свободните етикети са за вътрешна употреба и нямат страница.
        SitemapSections.Tags => _context.Tags
            .AsNoTracking()
            .Where(red => red.IsActive && red.Kind != TagKind.Free)
            .OrderBy(red => red.Slug)
            .Select(red => new SitemapRed(red.Slug, null, red.Kind, red.UpdatedAt, red.CreatedAt)),

        _ => throw new ArgumentOutOfRangeException(nameof(chast), chast, "Непозната част."),
    };

    private static string? Pat(string chast, SitemapRed red) => chast switch
    {
        SitemapSections.Categories => PublicPaths.Category(red.Slug),
        SitemapSections.Products => PublicPaths.Product(red.Slug),
        SitemapSections.Brands => PublicPaths.Brand(red.Slug),
        SitemapSections.Series => PublicPaths.Series(red.BrandSlug ?? string.Empty, red.Slug),
        SitemapSections.Tags => red.Kind is { } vid ? PublicPaths.Tag(vid, red.Slug) : null,
        _ => null,
    };
}
