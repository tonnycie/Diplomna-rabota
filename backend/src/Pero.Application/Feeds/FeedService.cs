using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Pero.Application.Common.Interfaces;
using Pero.Application.Common.Models;
using Pero.Domain.Audit;
using Pero.Domain.Catalog;
using Pero.Domain.Common;
using Pero.Domain.Feeds;
using Pero.Domain.Media;
using Pero.Domain.Settings;
using Pero.Domain.Stock;

namespace Pero.Application.Feeds;

/// <summary>
/// Динамичните фидове (Етап 3). Генерирането е предварително, не при заявка
/// (`07-dinamichni-fidove.md`): фонова задача пише файла по интервала на фида,
/// а публичната точка само сервира последния готов — fetch-ът на платформата
/// никога не чака, а наша грешка никога не ѝ дава 500.
///
/// Ред = вариант, `item_group_id` = продуктът (решение 2); availability — по
/// StockAvailability, същата логика като витрината; цените са в EUR (Р48);
/// `google_product_category` е една обща стойност за магазина (решение 1).
/// </summary>
public class FeedService : IFeedService
{
    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly IPeroDbContext _context;
    private readonly IFeedFileStorage _hranilishte;
    private readonly IAppUrls _urls;
    private readonly IAuditLog _audit;
    private readonly IDateTime _clock;
    private readonly ILogger<FeedService> _logger;

    public FeedService(
        IPeroDbContext context,
        IFeedFileStorage hranilishte,
        IAppUrls urls,
        IAuditLog audit,
        IDateTime clock,
        ILogger<FeedService> logger)
    {
        _context = context;
        _hranilishte = hranilishte;
        _urls = urls;
        _audit = audit;
        _clock = clock;
        _logger = logger;
    }

    // --- CRUD -------------------------------------------------------------------

    public async Task<IReadOnlyList<FeedDto>> ListAsync(CancellationToken cancellationToken = default)
    {
        var fidove = await _context.Feeds
            .AsNoTracking()
            .OrderBy(feed => feed.Name)
            .ThenBy(feed => feed.Id)
            .ToListAsync(cancellationToken);

        var posledniFetchove = await _context.FeedFetchLogs
            .AsNoTracking()
            .GroupBy(red => red.FeedId)
            .Select(grupa => new { FeedId = grupa.Key, Posleden = grupa.Max(red => red.FetchedAt) })
            .ToDictionaryAsync(red => red.FeedId, red => red.Posleden, cancellationToken);

        var preporachan = FeedIntervals.Preporachan(await BroyProduktiAsync(cancellationToken));

        return fidove
            .Select(feed => Dto(
                feed,
                preporachan,

                // Изрично null при липса: GetValueOrDefault за структура би
                // върнал 01.01.0001 и панелът би показал измислена дата.
                posledniFetchove.TryGetValue(feed.Id, out var posleden)
                    ? posleden
                    : null))
            .ToList();
    }

    public async Task<Result<FeedDto>> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var feed = await _context.Feeds
            .AsNoTracking()
            .FirstOrDefaultAsync(red => red.Id == id, cancellationToken);

        if (feed is null)
        {
            return Result<FeedDto>.Failure("feed.not_found", "Няма такъв фид.");
        }

        return Result<FeedDto>.Success(await DtoAsync(feed, cancellationToken));
    }

    public async Task<Result<FeedDto>> CreateAsync(
        FeedSaveRequest request,
        CancellationToken cancellationToken = default)
    {
        var feed = new Feed
        {
            Id = Guid.CreateVersion7(),
            Token = FeedToken.Nov(),
        };

        Popalni(feed, request);

        _context.Feeds.Add(feed);

        await _context.SaveChangesAsync(cancellationToken);

        return Result<FeedDto>.Success(await DtoAsync(feed, cancellationToken));
    }

    public async Task<Result<FeedDto>> UpdateAsync(
        Guid id,
        FeedSaveRequest request,
        CancellationToken cancellationToken = default)
    {
        var feed = await _context.Feeds.FirstOrDefaultAsync(red => red.Id == id, cancellationToken);

        if (feed is null)
        {
            return Result<FeedDto>.Failure("feed.not_found", "Няма такъв фид.");
        }

        Popalni(feed, request);

        await _context.SaveChangesAsync(cancellationToken);

        return Result<FeedDto>.Success(await DtoAsync(feed, cancellationToken));
    }

    public async Task<Result<bool>> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var feed = await _context.Feeds.FirstOrDefaultAsync(red => red.Id == id, cancellationToken);

        if (feed is null)
        {
            return Result<bool>.Failure("feed.not_found", "Няма такъв фид.");
        }

        var pat = feed.FilePath;

        // Логът на тегленията пада с каскадата (`10-baza-danni.md`).
        _context.Feeds.Remove(feed);

        await _context.SaveChangesAsync(cancellationToken);

        if (pat is not null)
        {
            _hranilishte.Delete(pat);
        }

        return Result<bool>.Success(true);
    }

    public async Task<Result<FeedDto>> RotateTokenAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var feed = await _context.Feeds.FirstOrDefaultAsync(red => red.Id == id, cancellationToken);

        if (feed is null)
        {
            return Result<FeedDto>.Failure("feed.not_found", "Няма такъв фид.");
        }

        feed.Token = FeedToken.Nov();

        await _context.SaveChangesAsync(cancellationToken);

        return Result<FeedDto>.Success(await DtoAsync(feed, cancellationToken));
    }

    // --- Генерирането --------------------------------------------------------------

    public async Task<Result<FeedGenerateResult>> GenerateAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var feed = await _context.Feeds.FirstOrDefaultAsync(red => red.Id == id, cancellationToken);

        if (feed is null)
        {
            return Result<FeedGenerateResult>.Failure("feed.not_found", "Няма такъв фид.");
        }

        try
        {
            var rezultat = await GenerirayAsync(feed, cancellationToken);

            // Ръчното генериране е действие на човек и влиза в одита;
            // фоновото по график е статистика във Feeds, не дневник.
            _audit.Add(
                AuditActions.FeedGenerated,
                entityType: Feed.AuditType,
                entityId: feed.Id.ToString(),
                changes: new
                {
                    ime = feed.Name,
                    produkti = rezultat.Products,
                    propusnati = rezultat.Skipped,
                });

            await _context.SaveChangesAsync(cancellationToken);

            return Result<FeedGenerateResult>.Success(rezultat);
        }
        catch (Exception izklyuchenie)
        {
            _logger.LogError(izklyuchenie, "Фидът {Ime} не се генерира.", feed.Name);

            feed.LastError = izklyuchenie.Message;

            await _context.SaveChangesAsync(cancellationToken);

            return Result<FeedGenerateResult>.Failure(
                "feed.generate_failed",
                $"Генерирането се провали: {izklyuchenie.Message}. Старият файл остава.");
        }
    }

    public async Task<int> GenerateDueAsync(CancellationToken cancellationToken = default)
    {
        var sega = _clock.Now;

        var uzreli = await _context.Feeds
            .Where(feed => feed.IsActive)
            .ToListAsync(cancellationToken);

        var generirani = 0;

        foreach (var feed in uzreli)
        {
            var sleduvashto = feed.LastGeneratedAt?.AddMinutes(feed.IntervalMinutes);

            if (sleduvashto is { } moment && moment > sega)
            {
                continue;
            }

            try
            {
                await GenerirayAsync(feed, cancellationToken);
                generirani++;
            }
            catch (Exception izklyuchenie)
            {
                // Един счупен фид не спира другите; грешката се пази на фида,
                // а последният добър файл продължава да се сервира.
                _logger.LogError(izklyuchenie, "Фидът {Ime} не се генерира.", feed.Name);

                feed.LastError = izklyuchenie.Message;
                feed.LastGeneratedAt = sega;
            }

            await _context.SaveChangesAsync(cancellationToken);
        }

        // Чистката на лога: пазят се 90 дни (`10-baza-danni.md`).
        var granica = sega.AddDays(-FeedFetchLog.RetentionDays);

        await _context.FeedFetchLogs
            .Where(red => red.FetchedAt < granica)
            .ExecuteDeleteAsync(cancellationToken);

        return generirani;
    }

    /// <summary>Сглобява и записва файла; обновява статистиката на фида.</summary>
    private async Task<FeedGenerateResult> GenerirayAsync(
        Feed feed,
        CancellationToken cancellationToken)
    {
        var hronometar = Stopwatch.StartNew();

        var filtri = Filtri(feed.FiltersJson);
        var polja = Polja(feed.ColumnsJson);
        var dialekt = FeedDialect.Za(feed.Kind);

        var (redove, propusnati) = await RedoveAsync(feed.Kind, filtri, cancellationToken);

        var sadarzhanie = feed.Format == FeedFormat.Tsv
            ? FeedTsvWriter.Sglobi(dialekt, redove, polja)
            : FeedXmlWriter.Sglobi(
                "Перо — продуктов фид",
                _urls.ProductPage(string.Empty),
                dialekt,
                redove,
                polja);

        var pat = FeedFilePaths.For(feed.Id, feed.Format);

        // Във временен файл + атомарно преместване: който тегли точно сега,
        // получава цял файл — стария или новия, никога половин.
        await _hranilishte.SaveAtomicAsync(pat, Encoding.UTF8.GetBytes(sadarzhanie), cancellationToken);

        feed.FilePath = pat;
        feed.LastGeneratedAt = _clock.Now;
        feed.LastProductCount = redove.Count;
        feed.LastSkippedCount = propusnati;
        feed.LastError = null;

        await _context.SaveChangesAsync(cancellationToken);

        return new FeedGenerateResult(redove.Count, propusnati, hronometar.ElapsedMilliseconds);
    }

    /// <summary>
    /// Редовете на фида: публикуваните продукти, ред = вариант. Пропуснатите
    /// без снимка или цена се броят само при маркетинговите фидове (решение
    /// 12) — Google би ги отказал така или иначе; общият XML е пренос и носи
    /// всичко.
    /// </summary>
    private async Task<(List<FeedItem> Redove, int Propusnati)> RedoveAsync(
        FeedKind kind,
        FeedFilters filtri,
        CancellationToken cancellationToken)
    {
        var zayavka = _context.Products
            .AsNoTracking()
            .Where(produkt => produkt.Status == ProductStatus.Published);

        if (filtri.Kinds is { Length: > 0 })
        {
            var vidove = filtri.Kinds
                .Select(vid => Enum.Parse<ProductKind>(vid, ignoreCase: true))
                .ToList();

            zayavka = zayavka.Where(produkt => vidove.Contains(produkt.Kind));
        }

        var kategorii = await _context.Categories
            .AsNoTracking()
            .Select(red => new { red.Id, red.Name, red.Path })
            .ToListAsync(cancellationToken);

        var imePoKategoriya = kategorii.ToDictionary(red => red.Id, red => red.Name);
        var patPoKategoriya = kategorii.ToDictionary(red => red.Id, red => red.Path);

        if (filtri.CategoryIds is { Length: > 0 })
        {
            var patishta = filtri.CategoryIds
                .Select(id => patPoKategoriya.GetValueOrDefault(id))
                .Where(pat => !string.IsNullOrEmpty(pat))
                .ToList();

            var vObhvata = kategorii
                .Where(red => patishta.Any(pat => red.Path.StartsWith(pat!, StringComparison.Ordinal)))
                .Select(red => red.Id)
                .ToList();

            zayavka = zayavka.Where(produkt => _context.ProductCategories.Any(vrazka =>
                vrazka.ProductId == produkt.Id && vObhvata.Contains(vrazka.CategoryId)));
        }

        var produkti = await zayavka
            .Include(produkt => produkt.Brand)
            .Include(produkt => produkt.Images)
            .Include(produkt => produkt.Variants)
                .ThenInclude(variant => variant.Values)
                    .ThenInclude(stoynost => stoynost.AttributeValue)
            .OrderBy(produkt => produkt.Number)
            .ToListAsync(cancellationToken);

        var obshtaKategoriya = await _context.SiteSettings
            .AsNoTracking()
            .Where(red => red.Key == ShopSettingKeys.GoogleProductCategory)
            .Select(red => red.Value)
            .FirstOrDefaultAsync(cancellationToken);

        obshtaKategoriya = string.IsNullOrWhiteSpace(obshtaKategoriya) ? null : obshtaKategoriya.Trim();

        var marketingov = kind != FeedKind.GenericXml;
        var redove = new List<FeedItem>();
        var propusnati = 0;

        foreach (var produkt in produkti)
        {
            var galeriya = produkt.Images
                .OrderByDescending(snimka => snimka.Role == ProductImageRole.Main)
                .ThenBy(snimka => snimka.SortOrder)
                .ThenBy(snimka => snimka.Id)
                .ToList();

            var opisanie = HtmlText.Plain(produkt.Description);

            if (opisanie.Length == 0)
            {
                opisanie = produkt.ShortDescriptionText;
            }

            // Google приема до 5000 знака.
            if (opisanie.Length > 5000)
            {
                opisanie = opisanie[..5000];
            }

            var pat = ChetimPat(produkt.CategoryId, patPoKategoriya, imePoKategoriya);

            var varianti = produkt.Variants
                .Where(variant => variant.IsActive)
                .OrderBy(variant => variant.SortOrder)
                .ThenBy(variant => variant.Id)
                .ToList();

            foreach (var variant in varianti)
            {
                var vNalichnost = StockAvailability.MozheDaSeKupi(StockFacts.Of(variant));

                // Изчерпаните влизат като out_of_stock по подразбиране;
                // настройката може да ги махне (решение 11).
                if (!vNalichnost && !filtri.IncludeOutOfStock)
                {
                    continue;
                }

                // Снимката на варианта, инак главната на продукта.
                var snimka = variant.ProductImageId is { } snimkaId
                    ? galeriya.FirstOrDefault(red => red.Id == snimkaId) ?? galeriya.FirstOrDefault()
                    : galeriya.FirstOrDefault();

                if (marketingov && (snimka is null || variant.Price <= 0))
                {
                    // Google отказва ред без снимка или цена — отпада с брояч
                    // „пропуснати“ (решение 12).
                    propusnati++;

                    continue;
                }

                var osi = variant.Values
                    .Select(stoynost => stoynost.AttributeValue?.Name)
                    .Where(ime => !string.IsNullOrEmpty(ime))
                    .ToList();

                var zaglavie = osi.Count > 0
                    ? produkt.Name + " - " + string.Join(", ", osi)
                    : produkt.Name;

                var adres = _urls.ProductPage(produkt.Slug);

                if (varianti.Count > 1)
                {
                    adres += "?variant=" + variant.Id;
                }

                var dopalnitelni = galeriya
                    .Where(red => red != snimka)
                    .Take(10)
                    .Select(red => _urls.MediaFile(red.MediaAssetId, MediaVariants.Zoom))
                    .ToList();

                redove.Add(new FeedItem(
                    Id: variant.Sku ?? variant.Id.ToString("N"),
                    Title: zaglavie,
                    Description: opisanie,
                    Link: adres,
                    ImageLink: snimka is null
                        ? null
                        : _urls.MediaFile(snimka.MediaAssetId, MediaVariants.Zoom),
                    AdditionalImageLinks: dopalnitelni,
                    Price: variant.Price,
                    SalePrice: variant.SalePrice,
                    SalePriceEffectiveDate: PeriodNaPromociyata(variant),
                    InStock: vNalichnost,
                    Brand: produkt.Brand?.Name,
                    Gtin: variant.Gtin,
                    Mpn: variant.Mpn,
                    ItemGroupId: varianti.Count > 1
                        ? produkt.Number.ToString(CultureInfo.InvariantCulture)
                        : null,
                    ProductType: pat,
                    GoogleProductCategory: obshtaKategoriya,
                    ShippingWeightKg: variant.WeightGrams is { } gramove ? gramove / 1000m : null));
            }
        }

        return (redove, propusnati);
    }

    /// <summary>„начало/край“ в ISO 8601 — само когато промоцията има и двете.</summary>
    private static string? PeriodNaPromociyata(ProductVariant variant)
    {
        if (variant.SalePrice is null
            || variant.SaleStartsAt is not { } ot
            || variant.SaleEndsAt is not { } do_)
        {
            return null;
        }

        return ot.ToString("yyyy-MM-dd'T'HH:mmK", CultureInfo.InvariantCulture)
            + "/"
            + do_.ToString("yyyy-MM-dd'T'HH:mmK", CultureInfo.InvariantCulture);
    }

    private static string ChetimPat(
        Guid kategoriyaId,
        IReadOnlyDictionary<Guid, string> patPoKategoriya,
        IReadOnlyDictionary<Guid, string> imePoKategoriya)
    {
        var pat = patPoKategoriya.GetValueOrDefault(kategoriyaId);

        if (string.IsNullOrEmpty(pat))
        {
            return string.Empty;
        }

        var imena = CategoryTree.IdsInPath(pat)
            .Select(id => imePoKategoriya.GetValueOrDefault(id))
            .Where(ime => !string.IsNullOrEmpty(ime));

        return string.Join(" > ", imena);
    }

    // --- Публичната точка -------------------------------------------------------------

    public async Task<FeedFile?> PublicFileAsync(
        string token,
        CancellationToken cancellationToken = default)
    {
        if (!FeedToken.IzglezhdaValiden(token))
        {
            return null;
        }

        var feed = await _context.Feeds
            .AsNoTracking()
            .FirstOrDefaultAsync(red => red.Token == token && red.IsActive, cancellationToken);

        if (feed?.FilePath is null
            || feed.LastGeneratedAt is null
            || !_hranilishte.Exists(feed.FilePath))
        {
            return null;
        }

        return new FeedFile(
            feed.Id,
            _hranilishte.OpenRead(feed.FilePath),
            _hranilishte.Size(feed.FilePath),
            feed.Format == FeedFormat.Tsv ? FeedTsvWriter.ContentType : FeedXmlWriter.ContentType,

            // Генерирането е единственото, което сменя файла — моментът му е
            // готов ETag без четене на байтовете.
            $"\"feed-{feed.LastGeneratedAt.Value.UtcTicks}\"",
            feed.LastGeneratedAt.Value);
    }

    public async Task LogFetchAsync(
        Guid feedId,
        int statusCode,
        long bytes,
        string? userAgent,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        _context.FeedFetchLogs.Add(new FeedFetchLog
        {
            Id = Guid.CreateVersion7(),
            FeedId = feedId,
            FetchedAt = _clock.Now,
            StatusCode = statusCode,
            Bytes = bytes,
            UserAgent = Otryazan(userAgent, FeedFetchLog.UserAgentMaxLength),
            IpAddress = Otryazan(ipAddress, FeedFetchLog.IpMaxLength),
        });

        await _context.SaveChangesAsync(cancellationToken);
    }

    // --- Помощници ----------------------------------------------------------------------

    private void Popalni(Feed feed, FeedSaveRequest request)
    {
        feed.Kind = Enum.Parse<FeedKind>(request.Kind, ignoreCase: true);
        feed.Name = request.Name.Trim();
        feed.Format = Enum.Parse<FeedFormat>(request.Format, ignoreCase: true);
        feed.IntervalMinutes = request.IntervalMinutes;
        feed.ColumnsJson = JsonSerializer.Serialize(
            request.Columns ?? FeedPolja.Vsichki, Json);
        feed.FiltersJson = JsonSerializer.Serialize(request.Filters ?? new FeedFilters(), Json);
        feed.IsActive = request.IsActive;

        _ = _logger;
    }

    private async Task<FeedDto> DtoAsync(Feed feed, CancellationToken cancellationToken)
    {
        var posledenFetch = await _context.FeedFetchLogs
            .AsNoTracking()
            .Where(red => red.FeedId == feed.Id)
            .MaxAsync(red => (DateTimeOffset?)red.FetchedAt, cancellationToken);

        var preporachan = FeedIntervals.Preporachan(await BroyProduktiAsync(cancellationToken));

        return Dto(feed, preporachan, posledenFetch);
    }

    private FeedDto Dto(Feed feed, int preporachan, DateTimeOffset? posledenFetch) => new(
        feed.Id,
        feed.Kind.ToString(),
        feed.Name,
        feed.Format.ToString(),
        _urls.FeedUrl(feed.Token),
        feed.IntervalMinutes,
        preporachan,
        feed.IntervalMinutes < preporachan
            ? $"Избраният интервал е по-чест от препоръчания ({Opisanie(preporachan)}): "
              + "честото генериране на голям фид натоварва сайта, а платформите "
              + "и без това теглят по своя график."
            : null,
        Polja(feed.ColumnsJson).Order(StringComparer.Ordinal).ToArray(),
        Filtri(feed.FiltersJson),
        feed.IsActive,
        feed.LastGeneratedAt,
        feed.LastProductCount,
        feed.LastSkippedCount,
        feed.LastError,
        posledenFetch,
        feed.CreatedAt);

    private static string Opisanie(int minuti) => minuti switch
    {
        < 60 => $"{minuti} мин",
        < 1440 => $"{minuti / 60} ч",
        1440 => "24 ч",
        _ => "седмично",
    };

    private Task<int> BroyProduktiAsync(CancellationToken cancellationToken) =>
        _context.Products.CountAsync(
            produkt => produkt.Status == ProductStatus.Published, cancellationToken);

    internal static FeedFilters Filtri(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<FeedFilters>(json, Json) ?? new FeedFilters();
        }
        catch (JsonException)
        {
            return new FeedFilters();
        }
    }

    internal static IReadOnlySet<string> Polja(string json)
    {
        try
        {
            var izbrani = JsonSerializer.Deserialize<string[]>(json, Json);

            return izbrani is null or { Length: 0 }
                ? FeedPolja.PoPodrazbirane
                : izbrani.ToHashSet(StringComparer.Ordinal);
        }
        catch (JsonException)
        {
            return FeedPolja.PoPodrazbirane;
        }
    }

    private static string? Otryazan(string? tekst, int tavan) =>
        tekst is null || tekst.Length <= tavan ? tekst : tekst[..tavan];
}
