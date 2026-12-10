using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Pero.Application.Common.Interfaces;
using Pero.Application.Common.Models;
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

        var danni = await DanniAsync(kind, id, nastroyki, cancellationToken);

        if (danni is null)
        {
            return Result<SeoPreview>.Failure(
                "seo.preview_empty",
                $"Няма запис за преглед при вид „{kind}“.");
        }

        var (zapisId, ime, pat, stoynosti, svoeZaglavie, svoeOpisanie) = danni.Value;

        var zaglavie = Prazno(svoeZaglavie) ?? SeoTemplate.Popalni(
            Prazno(shablon.Title) ?? shablon.TitleDefault, stoynosti);

        var opisanie = Prazno(svoeOpisanie) ?? SeoTemplate.Popalni(
            Prazno(shablon.Description) ?? shablon.DescriptionDefault, stoynosti);

        return Result<SeoPreview>.Success(new SeoPreview(
            kind.ToString(),
            zapisId,
            ime,
            pat,
            zaglavie,
            opisanie,
            Prazno(svoeZaglavie) is null,
            Prazno(svoeOpisanie) is null));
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

    private async Task<(Guid? Id, string Ime, string Pat, Dictionary<string, string?> Stoynosti,
        string? SvoeZaglavie, string? SvoeOpisanie)?> DanniAsync(
        SeoPageKind kind,
        Guid? id,
        SeoSettings nastroyki,
        CancellationToken cancellationToken)
    {
        var ime = nastroyki.Site.Name;

        switch (kind)
        {
            case SeoPageKind.Home:
                return (null, ime, "/", new Dictionary<string, string?>(StringComparer.Ordinal)
                {
                    ["site"] = ime,
                    ["tagline"] = nastroyki.Site.Tagline,
                }, null, null);

            case SeoPageKind.Product:
            {
                var produkt = await _context.Products
                    .AsNoTracking()
                    .Where(red => id == null ? red.Status == ProductStatus.Published : red.Id == id)
                    .OrderBy(red => red.Name)
                    .Select(red => new
                    {
                        red.Id,
                        red.Name,
                        red.Slug,
                        red.MetaTitle,
                        red.MetaDescription,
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

                return (produkt.Id, produkt.Name, PublicPaths.Product(produkt.Slug),
                    new Dictionary<string, string?>(StringComparer.Ordinal)
                    {
                        ["name"] = produkt.Name,
                        ["brand"] = produkt.BrandName,
                        ["series"] = produkt.SeriesName,
                        ["category"] = produkt.CategoryName,
                        ["price"] = produkt.MinPrice is { } cena ? Pari(cena) : null,
                        ["site"] = ime,
                    },
                    produkt.MetaTitle, produkt.MetaDescription);
            }

            case SeoPageKind.Category:
            {
                var kategoriya = await _context.Categories
                    .AsNoTracking()
                    .Where(red => id == null ? red.IsActive : red.Id == id)
                    .OrderBy(red => red.Depth)
                    .ThenBy(red => red.SortOrder)
                    .Select(red => new
                    {
                        red.Id,
                        red.Name,
                        red.Slug,
                        red.MetaTitle,
                        red.MetaDescription,
                        ParentName = red.Parent == null ? null : red.Parent.Name,
                    })
                    .FirstOrDefaultAsync(cancellationToken);

                if (kategoriya is null)
                {
                    return null;
                }

                return (kategoriya.Id, kategoriya.Name, PublicPaths.Category(kategoriya.Slug),
                    new Dictionary<string, string?>(StringComparer.Ordinal)
                    {
                        ["name"] = kategoriya.Name,
                        ["parent"] = kategoriya.ParentName,
                        ["site"] = ime,
                    },
                    kategoriya.MetaTitle, kategoriya.MetaDescription);
            }

            case SeoPageKind.Brand:
            {
                var marka = await _context.Brands
                    .AsNoTracking()
                    .Where(red => id == null ? red.IsActive : red.Id == id)
                    .OrderBy(red => red.Name)
                    .Select(red => new { red.Id, red.Name, red.Slug, red.MetaTitle, red.MetaDescription })
                    .FirstOrDefaultAsync(cancellationToken);

                if (marka is null)
                {
                    return null;
                }

                return (marka.Id, marka.Name, PublicPaths.Brand(marka.Slug),
                    new Dictionary<string, string?>(StringComparer.Ordinal)
                    {
                        ["name"] = marka.Name,
                        ["site"] = ime,
                    },
                    marka.MetaTitle, marka.MetaDescription);
            }

            case SeoPageKind.Series:
            {
                var seriya = await _context.ProductSeries
                    .AsNoTracking()
                    .Where(red => id == null ? red.IsActive : red.Id == id)
                    .OrderBy(red => red.Name)
                    .Select(red => new
                    {
                        red.Id,
                        red.Name,
                        red.Slug,
                        red.MetaTitle,
                        red.MetaDescription,
                        BrandName = red.Brand == null ? null : red.Brand.Name,
                        BrandSlug = red.Brand == null ? string.Empty : red.Brand.Slug,
                    })
                    .FirstOrDefaultAsync(cancellationToken);

                if (seriya is null)
                {
                    return null;
                }

                return (seriya.Id, seriya.Name, PublicPaths.Series(seriya.BrandSlug, seriya.Slug),
                    new Dictionary<string, string?>(StringComparer.Ordinal)
                    {
                        ["name"] = seriya.Name,
                        ["brand"] = seriya.BrandName,
                        ["site"] = ime,
                    },
                    seriya.MetaTitle, seriya.MetaDescription);
            }

            case SeoPageKind.Tag:
            {
                var tag = await _context.Tags
                    .AsNoTracking()
                    .Where(red => id == null ? red.IsActive && red.Kind != TagKind.Free : red.Id == id)
                    .OrderBy(red => red.Name)
                    .Select(red => new { red.Id, red.Name, red.Slug, red.Kind, red.MetaTitle, red.MetaDescription })
                    .FirstOrDefaultAsync(cancellationToken);

                if (tag is null)
                {
                    return null;
                }

                return (tag.Id, tag.Name, PublicPaths.Tag(tag.Kind, tag.Slug) ?? "/",
                    new Dictionary<string, string?>(StringComparer.Ordinal)
                    {
                        ["name"] = tag.Name,
                        ["kind"] = tag.Kind.ToString(),
                        ["site"] = ime,
                    },
                    tag.MetaTitle, tag.MetaDescription);
            }

            default:
                // Статиите идват в Етап 15. Прегледът показва шаблона с
                // примерно име, вместо да отказва: човекът пише шаблона днес.
                return (null, "Статия", "/blog/primer",
                    new Dictionary<string, string?>(StringComparer.Ordinal)
                    {
                        ["name"] = "Как се избира перо",
                        ["site"] = ime,
                    },
                    null, null);
        }
    }

    /// <summary>
    /// Цената за шаблона. В евро, защото така се пази (Р5, Р48); двойното
    /// обозначаване в лева е показване и влиза с продуктовата страница.
    /// </summary>
    private static string Pari(decimal cena) => cena.ToString("N2", Bg) + " EUR";

    private static string? Prazno(string? stoynost) =>
        string.IsNullOrWhiteSpace(stoynost) ? null : stoynost.Trim();
}
