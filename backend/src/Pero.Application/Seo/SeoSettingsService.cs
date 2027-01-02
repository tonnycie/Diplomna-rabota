using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Pero.Application.Common.Interfaces;
using Pero.Application.Common.Models;
using Pero.Domain.Blog;
using Pero.Domain.Catalog;
using Pero.Domain.Seo;

namespace Pero.Application.Seo;

public class SeoSettingsService : ISeoSettingsService
{
    /// <summary>
    /// Таванът на `SiteSetting.Value` от Етап 0. Проверява се тук, а не само
    /// във валидатора: услугата се вика и от сеитбата, а отрязан `robots.txt`
    /// е файл, който казва нещо друго от написаното.
    /// </summary>
    private const int TavanNaStoynost = 2000;

    private static readonly CultureInfo Bg = CultureInfo.GetCultureInfo("bg-BG");

    private readonly IPeroDbContext _context;
    private readonly IDateTime _chasovnik;

    public SeoSettingsService(IPeroDbContext context, IDateTime chasovnik)
    {
        _context = context;
        _chasovnik = chasovnik;
    }

    public async Task<SeoSettings> GetAsync(CancellationToken cancellationToken = default)
    {
        var redove = await _context.SiteSettings
            .AsNoTracking()
            .ToDictionaryAsync(
                nastroyka => nastroyka.Key,
                nastroyka => nastroyka.Value,
                StringComparer.Ordinal,
                cancellationToken);

        return Sglobi(redove);
    }

    public async Task<Result<SeoSettings>> SetAsync(
        SeoSettingsRequest request,
        CancellationToken cancellationToken = default)
    {
        // Непозната променлива — отказ, не тихо оставяне. Проверката е и във
        // валидатора, за да стане грешка по поле; тук е втори път, защото
        // услугата се вика и от сеитбата.
        foreach (var shablon in request.Templates)
        {
            if (!Enum.TryParse<SeoPageKind>(shablon.Kind, ignoreCase: true, out var vid))
            {
                return Result<SeoSettings>.Failure(
                    "seo.template_invalid", $"Непознат вид страница: „{shablon.Kind}“.");
            }

            var nepoznati = SeoTemplate.Nepoznati(shablon.Title, vid)
                .Concat(SeoTemplate.Nepoznati(shablon.Description, vid))
                .Distinct(StringComparer.Ordinal)
                .ToList();

            if (nepoznati.Count > 0)
            {
                return Result<SeoSettings>.Failure(
                    "seo.template_invalid",
                    $"„{vid}“ не познава {string.Join(", ", nepoznati.Select(ime => "{{" + ime + "}}"))}."
                    + $" Позволените са: {string.Join(", ", SeoTemplate.Promenlivi(vid))}.");
            }
        }

        var robots = Prazno(request.RobotsTxt);

        if (robots is { Length: > TavanNaStoynost })
        {
            return Result<SeoSettings>.Failure(
                "seo.robots_too_long",
                $"Текстът е {robots.Length} знака, а таванът е {TavanNaStoynost}.");
        }

        if (SeoSettingKeys.ZabranyavaVsichko(robots) && !request.ConfirmRobotsBlocksAll)
        {
            return Result<SeoSettings>.Failure(
                "seo.robots_blocks_everything",
                "Редът „Disallow: /“ изключва целия магазин от търсачките."
                + " Ако това е нарочно, потвърди го с отметката.");
        }

        var zaZapis = new Dictionary<string, string?>(StringComparer.Ordinal);

        foreach (var shablon in request.Templates)
        {
            var vid = Enum.Parse<SeoPageKind>(shablon.Kind, ignoreCase: true);

            zaZapis[SeoSettingKeys.Zaglavie(vid)] = Prazno(shablon.Title);
            zaZapis[SeoSettingKeys.Opisanie(vid)] = Prazno(shablon.Description);
        }

        zaZapis[SeoSettingKeys.VtoroIme] = Prazno(request.AlternateName);
        zaZapis[SeoSettingKeys.KanonichenProizhod] = Prazno(request.CanonicalOrigin)?.TrimEnd('/');
        zaZapis[SeoSettingKeys.PravnoIme] = Prazno(request.LegalName);
        zaZapis[SeoSettingKeys.DdsNomer] = Prazno(request.VatId);
        zaZapis[SeoSettingKeys.Logo] = request.LogoMediaAssetId?.ToString();
        zaZapis[SeoSettingKeys.Grad] = Prazno(request.City);
        zaZapis[SeoSettingKeys.PoshtenskiKod] = Prazno(request.PostalCode);
        zaZapis[SeoSettingKeys.Darzhava] = Prazno(request.Country);
        zaZapis[SeoSettingKeys.Robots] = robots;
        zaZapis[SeoSettingKeys.IndeksiraChernovi] = request.IndexDrafts ? "true" : "false";
        zaZapis[SeoSettingKeys.IndeksiraFiltrirani] = request.IndexFiltered ? "true" : "false";

        // Профилите се пазят по един на ред: списък в една стойност, защото
        // три реда в таблица с ключ и стойност биха искали свой ред за всеки,
        // а редът им значи нещо само за показване.
        var profili = (request.SameAs ?? [])
            .Select(adres => adres.Trim())
            .Where(adres => adres.Length > 0)
            .ToList();

        zaZapis[SeoSettingKeys.SashtoKato] = profili.Count == 0
            ? null
            : string.Join('\n', profili);

        var dalgi = zaZapis
            .Where(dvoyka => dvoyka.Value is { Length: > TavanNaStoynost })
            .Select(dvoyka => dvoyka.Key)
            .ToList();

        if (dalgi.Count > 0)
        {
            return Result<SeoSettings>.Failure(
                "seo.value_too_long",
                $"Стойността на {string.Join(", ", dalgi)} минава {TavanNaStoynost} знака.");
        }

        var sashtestvuvashti = await _context.SiteSettings
            .Where(nastroyka => zaZapis.Keys.Contains(nastroyka.Key))
            .ToListAsync(cancellationToken);

        foreach (var (klyuch, stoynost) in zaZapis)
        {
            var red = sashtestvuvashti.Find(nastroyka =>
                string.Equals(nastroyka.Key, klyuch, StringComparison.Ordinal));

            if (red is null)
            {
                // Празна стойност не се записва като ред: липсващият ключ и
                // ключът с празна стойност значат едно и също — „вземи
                // подразбирането“ — а два начина за едно състояние се
                // разминават при първото четене.
                if (stoynost is null)
                {
                    continue;
                }

                _context.SiteSettings.Add(new Domain.Settings.SiteSetting
                {
                    Key = klyuch,
                    Value = stoynost,
                    UpdatedAt = _chasovnik.Now,
                });

                continue;
            }

            if (string.Equals(red.Value, stoynost, StringComparison.Ordinal))
            {
                continue;
            }

            red.Value = stoynost;
            red.UpdatedAt = _chasovnik.Now;
        }

        await _context.SaveChangesAsync(cancellationToken);

        return Result<SeoSettings>.Success(await GetAsync(cancellationToken));
    }

    public async Task<Result<SeoPreview>> PreviewAsync(
        SeoPageKind kind,
        Guid? id,
        CancellationToken cancellationToken = default)
    {
        var nastroyki = await GetAsync(cancellationToken);
        var shablon = nastroyki.Templates.First(red =>
            string.Equals(red.Kind, kind.ToString(), StringComparison.Ordinal));

        var danni = await DanniAsync(kind, PageSelector.PoId(id), nastroyki, cancellationToken);

        if (danni is null)
        {
            return Result<SeoPreview>.Failure(
                "seo.preview_empty",
                $"Няма запис за преглед при вид „{kind}“.");
        }

        var (zaglavie, opisanie) = Tekstove(shablon, danni);

        return Result<SeoPreview>.Success(new SeoPreview(
            kind.ToString(),
            danni.Id,
            danni.Ime,
            danni.Pat,
            zaglavie,
            opisanie,
            Prazno(danni.SvoeZaglavie) is null,
            Prazno(danni.SvoeOpisanie) is null));
    }

    public async Task<Result<PageMeta>> PageAsync(
        SeoPageKind kind,
        PageSelector izbor,
        PageAddress adres,
        CancellationToken cancellationToken = default)
    {
        var nastroyki = await GetAsync(cancellationToken);
        var shablon = nastroyki.Templates.First(red =>
            string.Equals(red.Kind, kind.ToString(), StringComparison.Ordinal));

        var danni = await DanniAsync(kind, izbor, nastroyki, cancellationToken);

        if (danni is null)
        {
            return Result<PageMeta>.Failure(
                "page.not_found",
                $"Няма страница на този адрес.");
        }

        var (zaglavie, opisanie) = Tekstove(shablon, danni);

        // Двете решения се взимат от адреса, не от поле в базата (РР54):
        // каноничният адрес задържа само `page`, а филтрираната страница
        // носи `noindex, follow`.
        var proizhod = string.IsNullOrWhiteSpace(nastroyki.Site.CanonicalOrigin)
            ? adres.RequestOrigin
            : nastroyki.Site.CanonicalOrigin;

        var robots = MetaRobots.Reshi(new SeoRobotsFacts(
            danni.Publikuvan,
            CanonicalUrl.Filtriran(adres.Query),
            nastroyki.IndexDrafts,
            nastroyki.IndexFiltered));

        return Result<PageMeta>.Success(new PageMeta(
            kind.ToString(),
            danni.Id,
            danni.Ime,
            zaglavie,
            opisanie,
            CanonicalUrl.Palen(proizhod, adres.Path, adres.Query),
            robots,
            danni.Publikuvan,
            await TrohiAsync(kind, danni, cancellationToken)));
    }

    // --- Помощници --------------------------------------------------------

    private static SeoSettings Sglobi(Dictionary<string, string?> redove)
    {
        string? Cheti(string klyuch) =>
            redove.TryGetValue(klyuch, out var stoynost) ? Prazno(stoynost) : null;

        var shabloni = Enum.GetValues<SeoPageKind>()
            .Select(vid => new SeoTemplateItem(
                vid.ToString(),
                Cheti(SeoSettingKeys.Zaglavie(vid)) ?? string.Empty,
                Cheti(SeoSettingKeys.Opisanie(vid)) ?? string.Empty,
                SeoTemplate.Promenlivi(vid),
                SeoTemplate.ZaglavieNaPodrazbirane(vid),
                SeoTemplate.OpisanieNaPodrazbirane(vid)))
            .ToList();

        var profili = (Cheti(SeoSettingKeys.SashtoKato) ?? string.Empty)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToList();

        Guid? logo = Guid.TryParse(Cheti(SeoSettingKeys.Logo), out var idNaLogo) ? idNaLogo : null;

        return new SeoSettings(
            shabloni,
            new SeoSiteInfo(
                Cheti("Site.Name") ?? "Перо",
                Cheti(SeoSettingKeys.VtoroIme),
                Cheti("Site.Tagline"),
                Cheti(SeoSettingKeys.KanonichenProizhod)),
            new SeoOrganizationInfo(
                Cheti(SeoSettingKeys.PravnoIme),
                Cheti(SeoSettingKeys.DdsNomer),
                logo,
                Cheti("Site.Email"),
                Cheti("Site.Phone"),
                Cheti("Site.Address"),
                Cheti(SeoSettingKeys.Grad),
                Cheti(SeoSettingKeys.PoshtenskiKod),
                Cheti(SeoSettingKeys.Darzhava) ?? "BG",
                profili),
            Cheti(SeoSettingKeys.Robots) ?? SeoSettingKeys.RobotsNaPodrazbirane,
            SeoSettingKeys.RobotsNaPodrazbirane,
            string.Equals(Cheti(SeoSettingKeys.IndeksiraChernovi), "true", StringComparison.OrdinalIgnoreCase),
            string.Equals(Cheti(SeoSettingKeys.IndeksiraFiltrirani), "true", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Данните за една страница: името, адресът, стойностите за шаблона,
    /// собствените мета полета, състоянието и откъде идват трохите.
    /// </summary>
    private sealed record StranicaDanni(
        Guid? Id,
        string Ime,
        string Pat,
        Dictionary<string, string?> Stoynosti,
        string? SvoeZaglavie,
        string? SvoeOpisanie,
        bool Publikuvan,
        Guid? KategoriyaId,
        PageBreadcrumb? Roditel);

    private async Task<StranicaDanni?> DanniAsync(
        SeoPageKind kind,
        PageSelector izbor,
        SeoSettings nastroyki,
        CancellationToken cancellationToken)
    {
        var ime = nastroyki.Site.Name;

        switch (kind)
        {
            case SeoPageKind.Home:
                return new StranicaDanni(
                    null,
                    ime,
                    "/",
                    new Dictionary<string, string?>(StringComparer.Ordinal)
                    {
                        ["site"] = ime,
                        ["tagline"] = nastroyki.Site.Tagline,
                    },
                    null,
                    null,
                    true,
                    null,
                    null);

            case SeoPageKind.Product:
            {
                var zapitvane = _context.Products.AsNoTracking();

                zapitvane = izbor switch
                {
                    { Id: { } id } => zapitvane.Where(red => red.Id == id),
                    { Slug: { } slug } => zapitvane.Where(red => red.Slug == slug),
                    _ => zapitvane.Where(red => red.Status == ProductStatus.Published),
                };

                var produkt = await zapitvane
                    .OrderBy(red => red.Name)
                    .Select(red => new
                    {
                        red.Id,
                        red.Name,
                        red.Slug,
                        red.Status,
                        red.MetaTitle,
                        red.MetaDescription,
                        red.CategoryId,
                        BrandName = red.Brand == null ? null : red.Brand.Name,
                        SeriesName = red.ProductSeries == null ? null : red.ProductSeries.Name,
                        CategoryName = red.Category == null ? null : red.Category.Name,
                        MinPrice = red.Variants
                            .Where(variant => variant.IsActive)
                            .Min(variant => (decimal?)variant.Price),
                    })
                    .FirstOrDefaultAsync(cancellationToken);

                if (produkt is null)
                {
                    return null;
                }

                return new StranicaDanni(
                    produkt.Id,
                    produkt.Name,
                    PublicPaths.Product(produkt.Slug),
                    new Dictionary<string, string?>(StringComparer.Ordinal)
                    {
                        ["name"] = produkt.Name,
                        ["brand"] = produkt.BrandName,
                        ["series"] = produkt.SeriesName,
                        ["category"] = produkt.CategoryName,
                        ["price"] = produkt.MinPrice is { } cena ? Pari(cena) : null,
                        ["site"] = ime,
                    },
                    produkt.MetaTitle,
                    produkt.MetaDescription,
                    produkt.Status == ProductStatus.Published,
                    produkt.CategoryId,
                    null);
            }

            case SeoPageKind.Category:
            {
                var zapitvane = _context.Categories.AsNoTracking();

                zapitvane = izbor switch
                {
                    { Id: { } id } => zapitvane.Where(red => red.Id == id),
                    { Slug: { } slug } => zapitvane.Where(red => red.Slug == slug),
                    _ => zapitvane.Where(red => red.IsActive),
                };

                var kategoriya = await zapitvane
                    .OrderBy(red => red.Depth)
                    .ThenBy(red => red.SortOrder)
                    .Select(red => new
                    {
                        red.Id,
                        red.Name,
                        red.Slug,
                        red.IsActive,
                        red.MetaTitle,
                        red.MetaDescription,
                        ParentName = red.Parent == null ? null : red.Parent.Name,
                    })
                    .FirstOrDefaultAsync(cancellationToken);

                if (kategoriya is null)
                {
                    return null;
                }

                return new StranicaDanni(
                    kategoriya.Id,
                    kategoriya.Name,
                    PublicPaths.Category(kategoriya.Slug),
                    new Dictionary<string, string?>(StringComparer.Ordinal)
                    {
                        ["name"] = kategoriya.Name,
                        ["parent"] = kategoriya.ParentName,
                        ["site"] = ime,
                    },
                    kategoriya.MetaTitle,
                    kategoriya.MetaDescription,
                    kategoriya.IsActive,
                    kategoriya.Id,
                    null);
            }

            case SeoPageKind.Brand:
            {
                var zapitvane = _context.Brands.AsNoTracking();

                zapitvane = izbor switch
                {
                    { Id: { } id } => zapitvane.Where(red => red.Id == id),
                    { Slug: { } slug } => zapitvane.Where(red => red.Slug == slug),
                    _ => zapitvane.Where(red => red.IsActive),
                };

                var marka = await zapitvane
                    .OrderBy(red => red.Name)
                    .Select(red => new
                    {
                        red.Id,
                        red.Name,
                        red.Slug,
                        red.IsActive,
                        red.MetaTitle,
                        red.MetaDescription,
                    })
                    .FirstOrDefaultAsync(cancellationToken);

                if (marka is null)
                {
                    return null;
                }

                return new StranicaDanni(
                    marka.Id,
                    marka.Name,
                    PublicPaths.Brand(marka.Slug),
                    new Dictionary<string, string?>(StringComparer.Ordinal)
                    {
                        ["name"] = marka.Name,
                        ["site"] = ime,
                    },
                    marka.MetaTitle,
                    marka.MetaDescription,
                    marka.IsActive,
                    null,
                    null);
            }

            case SeoPageKind.Series:
            {
                var zapitvane = _context.ProductSeries.AsNoTracking();

                zapitvane = izbor switch
                {
                    { Id: { } id } => zapitvane.Where(red => red.Id == id),

                    // Адресът на серията съдържа адреса на марката: „Sonnet“
                    // сам не значи нищо и slug-ът е уникален само в марката.
                    { Slug: { } slug, ParentSlug: { } marka } => zapitvane.Where(red =>
                        red.Slug == slug && red.Brand != null && red.Brand.Slug == marka),

                    { Slug: not null } => zapitvane.Where(red => false),

                    _ => zapitvane.Where(red => red.IsActive),
                };

                var seriya = await zapitvane
                    .OrderBy(red => red.Name)
                    .Select(red => new
                    {
                        red.Id,
                        red.Name,
                        red.Slug,
                        red.IsActive,
                        red.MetaTitle,
                        red.MetaDescription,
                        BrandName = red.Brand == null ? null : red.Brand.Name,
                        BrandSlug = red.Brand == null ? string.Empty : red.Brand.Slug,
                        BrandActive = red.Brand != null && red.Brand.IsActive,
                    })
                    .FirstOrDefaultAsync(cancellationToken);

                if (seriya is null)
                {
                    return null;
                }

                return new StranicaDanni(
                    seriya.Id,
                    seriya.Name,
                    PublicPaths.Series(seriya.BrandSlug, seriya.Slug),
                    new Dictionary<string, string?>(StringComparer.Ordinal)
                    {
                        ["name"] = seriya.Name,
                        ["brand"] = seriya.BrandName,
                        ["site"] = ime,
                    },
                    seriya.MetaTitle,
                    seriya.MetaDescription,

                    // Скрита марка значи скрита серия: адресът ѝ минава през
                    // марката, тъй че страницата не бива да се индексира.
                    seriya.IsActive && seriya.BrandActive,
                    null,
                    seriya.BrandName is null
                        ? null
                        : new PageBreadcrumb(seriya.BrandName, PublicPaths.Brand(seriya.BrandSlug)));
            }

            case SeoPageKind.Tag:
            {
                var zapitvane = _context.Tags.AsNoTracking();

                if (izbor is { Id: null, Slug: { } slug })
                {
                    // Отрезъкът в адреса носи вида: slug-ът е уникален само в
                    // рамките на вида. Непознат отрезък значи, че страницата
                    // я няма, а не че тагът е друг.
                    //
                    // Търсенето е по нулева стойност нарочно: `FirstOrDefault` върху
                    // самия енум връща първата стойност при несъвпадение, тъй че
                    // „/podaraci/nepoznat-vid/koleda“ би показало таг от друг вид.
                    if (izbor.ParentSlug is not { } otrezak)
                    {
                        return null;
                    }

                    var namereniya = Enum.GetValues<TagKind>()
                        .Where(stoynost => string.Equals(
                            PublicPaths.OtrezakNaVida(stoynost), otrezak, StringComparison.Ordinal))
                        .Cast<TagKind?>()
                        .FirstOrDefault();

                    if (namereniya is not { } vid)
                    {
                        return null;
                    }

                    zapitvane = zapitvane.Where(red => red.Slug == slug && red.Kind == vid);
                }
                else
                {
                    zapitvane = izbor switch
                    {
                        { Id: { } id } => zapitvane.Where(red => red.Id == id),
                        _ => zapitvane.Where(red => red.IsActive && red.Kind != TagKind.Free),
                    };
                }

                var tag = await zapitvane
                    .OrderBy(red => red.Name)
                    .Select(red => new
                    {
                        red.Id,
                        red.Name,
                        red.Slug,
                        red.Kind,
                        red.IsActive,
                        red.MetaTitle,
                        red.MetaDescription,
                    })
                    .FirstOrDefaultAsync(cancellationToken);

                if (tag is null)
                {
                    return null;
                }

                return new StranicaDanni(
                    tag.Id,
                    tag.Name,
                    PublicPaths.Tag(tag.Kind, tag.Slug) ?? "/",
                    new Dictionary<string, string?>(StringComparer.Ordinal)
                    {
                        ["name"] = tag.Name,
                        ["kind"] = tag.Kind.ToString(),
                        ["site"] = ime,
                    },
                    tag.MetaTitle,
                    tag.MetaDescription,
                    tag.IsActive && PublicPaths.Tag(tag.Kind, tag.Slug) is not null,
                    null,
                    null);
            }

            case SeoPageKind.Article when izbor is { Id: null, Slug: null }:
                // Прегледът в настройките без избран запис остава с примера
                // (5.2): човекът пише шаблона и преди първата статия.
                return PrimernaStatiya(ime);

            case SeoPageKind.Article:
            {
                var zapitvane = _context.BlogPosts.AsNoTracking();

                zapitvane = izbor.Id is { } id
                    ? zapitvane.Where(red => red.Id == id)
                    : zapitvane.Where(red => red.Slug == izbor.Slug);

                var statiya = await zapitvane
                    .Select(red => new
                    {
                        red.Id,
                        red.Title,
                        red.Slug,
                        red.Status,
                        Kategorii = red.Categories.Select(vrazka => vrazka.BlogCategoryId).ToList(),
                    })
                    .FirstOrDefaultAsync(cancellationToken);

                if (statiya is null)
                {
                    return null;
                }

                // Категорията в трохите е първата по реда на дървото (5.1) —
                // същата като над заглавието и на картата.
                var kategorii = await _context.BlogCategories
                    .AsNoTracking()
                    .Select(red => new { red.Id, red.ParentId, red.Name, red.Slug })
                    .ToListAsync(cancellationToken);

                var parva = BlogCategoryTree.Parva(
                    BlogCategoryTree.Podredi(kategorii.Select(red => new BlogTermNode(red.Id, red.ParentId, red.Name))),
                    statiya.Kategorii);

                var kategoriya = kategorii.FirstOrDefault(red => red.Id == parva);

                return new StranicaDanni(
                    statiya.Id,
                    statiya.Title,
                    PublicPaths.BlogPost(statiya.Slug),
                    new Dictionary<string, string?>(StringComparer.Ordinal)
                    {
                        ["name"] = statiya.Title,
                        ["site"] = ime,
                    },
                    null,
                    null,

                    // Черновата се отваря с `noindex` — като продукта.
                    statiya.Status == BlogPostStatus.Published,
                    null,
                    kategoriya is null
                        ? null
                        : new PageBreadcrumb(kategoriya.Name, PublicPaths.BlogCategory(kategoriya.Slug)));
            }

            default:
                return null;
        }
    }

    private static StranicaDanni PrimernaStatiya(string ime) =>
        new(
            null,
            "Статия",
            "/blog/primer",
            new Dictionary<string, string?>(StringComparer.Ordinal)
            {
                ["name"] = "Как се избира перо",
                ["site"] = ime,
            },
            null,
            null,
            true,
            null,
            null);

    /// <summary>
    /// Заглавието и описанието: своето поле бие шаблона, шаблонът бие
    /// подразбирането. На едно място, защото прегледът в панела и страницата
    /// на витрината трябва да дават един и същ текст.
    /// </summary>
    private static (string Zaglavie, string Opisanie) Tekstove(
        SeoTemplateItem shablon,
        StranicaDanni danni)
    {
        var zaglavie = Prazno(danni.SvoeZaglavie) ?? SeoTemplate.Popalni(
            Prazno(shablon.Title) ?? shablon.TitleDefault, danni.Stoynosti);

        var opisanie = Prazno(danni.SvoeOpisanie) ?? SeoTemplate.Popalni(
            Prazno(shablon.Description) ?? shablon.DescriptionDefault, danni.Stoynosti);

        return (zaglavie, opisanie);
    }

    /// <summary>
    /// Трохите. Категорията и продуктът ги вземат от материализирания път на
    /// категорията — едно запитване за цялата верига, вместо по едно на ниво.
    /// Началната страница няма трохи, а `BreadcrumbList` с един елемент не
    /// казва нищо, тъй че решението какво да се отрази е на рендирането.
    /// </summary>
    private async Task<IReadOnlyList<PageBreadcrumb>> TrohiAsync(
        SeoPageKind kind,
        StranicaDanni danni,
        CancellationToken cancellationToken)
    {
        if (kind == SeoPageKind.Home)
        {
            return [];
        }

        var trohi = new List<PageBreadcrumb>();

        // Статията е под блога (5.3): „Начало › Блог › категория › заглавие“, както в
        // макета. Продуктовите трохи са каталожна пътека и не почват от началото.
        if (kind == SeoPageKind.Article)
        {
            trohi.Add(new PageBreadcrumb("Начало", "/"));
            trohi.Add(new PageBreadcrumb("Блог", PublicPaths.Blog));
        }

        if (danni.KategoriyaId is { } kategoriya)
        {
            var pat = await _context.Categories
                .AsNoTracking()
                .Where(red => red.Id == kategoriya)
                .Select(red => red.Path)
                .FirstOrDefaultAsync(cancellationToken);

            if (pat is not null)
            {
                var idta = CategoryTree.IdsInPath(pat).ToList();

                var veriga = await _context.Categories
                    .AsNoTracking()
                    .Where(red => idta.Contains(red.Id))
                    .Select(red => new { red.Name, red.Slug, red.Depth })
                    .ToListAsync(cancellationToken);

                trohi.AddRange(veriga
                    .OrderBy(red => red.Depth)
                    .Select(red => new PageBreadcrumb(red.Name, PublicPaths.Category(red.Slug))));
            }
        }

        if (danni.Roditel is { } roditel)
        {
            trohi.Add(roditel);
        }

        if (kind != SeoPageKind.Category)
        {
            trohi.Add(new PageBreadcrumb(danni.Ime, danni.Pat));
        }

        return trohi;
    }

    /// <summary>
    /// Цената за шаблона. В евро, защото така се пази (Р5, Р48); двойното
    /// обозначаване в лева е показване и влиза с продуктовата страница.
    /// </summary>
    private static string Pari(decimal cena) => cena.ToString("N2", Bg) + " EUR";

    private static string? Prazno(string? stoynost) =>
        string.IsNullOrWhiteSpace(stoynost) ? null : stoynost.Trim();
}
