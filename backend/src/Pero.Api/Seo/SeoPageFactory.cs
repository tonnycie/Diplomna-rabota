using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;
using Pero.Application.Seo;
using Pero.Domain.Media;
using Pero.Domain.Seo;

namespace Pero.Api.Seo;

/// <summary>
/// Сглобява модела на страницата от настройките и записа. Заглавието,
/// описанието, каноничният адрес и `meta robots` идват от `ISeoSettingsService`
/// — същият път, по който панелът прави прегледа. Тук се добавя само
/// разметката, защото тя е въпрос на представяне.
/// </summary>
public class SeoPageFactory
{
    // Кирилицата остава кирилица, но ъгловите скоби и амперсандът се
    // екранират. Това не е козметика: JSON-LD се отпечатва вътре в
    // <script> и стойност, която съдържа </script>, би изнесла кода от
    // блока. Кирилицата се вписва от екранирането, тъй че се включва изрично.
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.BasicLatin, UnicodeRanges.Cyrillic),
    };

    private readonly ISeoSettingsService _seo;

    public SeoPageFactory(ISeoSettingsService seo)
    {
        _seo = seo;
    }

    /// <summary>
    /// Страницата на истински запис. Връща null, когато адресът не сочи към
    /// запис — контролерът го превръща в 404.
    /// </summary>
    public async Task<SeoPage?> BuildAsync(
        HttpRequest request,
        SeoPageKind kind,
        PageSelector izbor,
        string? intro = null,
        CancellationToken cancellationToken = default)
    {
        var adres = new PageAddress(Proizhod(request), request.Path, Parametri(request));

        var rezultat = await _seo.PageAsync(kind, izbor, adres, cancellationToken);

        if (!rezultat.Succeeded || rezultat.Value is not { } meta)
        {
            return null;
        }

        var nastroyki = await _seo.GetAsync(cancellationToken);

        return new SeoPage
        {
            Title = meta.Title,
            Description = meta.Description,
            CanonicalUrl = meta.CanonicalUrl,
            SiteName = nastroyki.Site.Name,
            Heading = meta.Name,
            Intro = intro ?? string.Empty,
            Robots = meta.Robots,
            Breadcrumbs = meta.Breadcrumbs,
            JsonLd = Razmetka(nastroyki, meta, Proizhod(request)),
        };
    }

    /// <summary>
    /// Страница без запис в базата — блогът до Етап 15. Носи `noindex`:
    /// заглушка в индекса на Google е по-лошо от липсваща страница.
    /// </summary>
    public async Task<SeoPage> ZaglushkaAsync(
        HttpRequest request,
        string title,
        string description,
        string heading,
        string intro,
        CancellationToken cancellationToken = default)
    {
        var nastroyki = await _seo.GetAsync(cancellationToken);
        var proizhod = Proizhod(request);

        var meta = new PageMeta(
            "Placeholder",
            null,
            heading,
            $"{title} — {nastroyki.Site.Name}",
            description,
            CanonicalUrl.Palen(proizhod, request.Path, Parametri(request)),
            MetaRobots.NoIndexNoFollow,
            false,
            []);

        return new SeoPage
        {
            Title = meta.Title,
            Description = meta.Description,
            CanonicalUrl = meta.CanonicalUrl,
            SiteName = nastroyki.Site.Name,
            Heading = heading,
            Intro = intro,
            Robots = meta.Robots,
            JsonLd = Razmetka(nastroyki, meta, proizhod),
        };
    }

    // --- Помощници --------------------------------------------------------

    private static string Proizhod(HttpRequest request) =>
        $"{request.Scheme}://{request.Host}";

    private static List<KeyValuePair<string, string?>> Parametri(HttpRequest request) =>
        request.Query
            .Select(dvoyka => new KeyValuePair<string, string?>(
                dvoyka.Key, dvoyka.Value.ToString()))
            .ToList();

    private static List<string> Razmetka(SeoSettings nastroyki, PageMeta meta, string proizhod)
    {
        var kanonichen = string.IsNullOrWhiteSpace(nastroyki.Site.CanonicalOrigin)
            ? proizhod
            : nastroyki.Site.CanonicalOrigin.TrimEnd('/');

        var blokove = new List<string>
        {
            JsonSerializer.Serialize(Organizaciya(nastroyki, kanonichen), JsonOptions),
            JsonSerializer.Serialize(Sayt(nastroyki, kanonichen), JsonOptions),
        };

        // `BreadcrumbList` с един елемент не казва нищо — страницата вече е
        // казала името си в заглавието и в H1.
        if (meta.Breadcrumbs.Count >= 2)
        {
            blokove.Add(JsonSerializer.Serialize(Trohi(meta, kanonichen), JsonOptions));
        }

        return blokove;
    }

    /// <summary>
    /// `Organization` и `OnlineStore` наведнъж: магазинът Е организация, а
    /// двата типа покриват и описанието на фирмата, и търговските свойства.
    /// Задължителни свойства Google не иска — принципът е „колкото повече
    /// релевантни, толкова по-добре“, затова празните полета се изхвърлят.
    /// </summary>
    private static Dictionary<string, object?> Organizaciya(SeoSettings nastroyki, string proizhod)
    {
        var organizaciya = nastroyki.Organization;

        var adres = Bez(new Dictionary<string, object?>
        {
            ["@type"] = "PostalAddress",
            ["streetAddress"] = organizaciya.StreetAddress,
            ["addressLocality"] = organizaciya.City,
            ["postalCode"] = organizaciya.PostalCode,
            ["addressCountry"] = organizaciya.Country,
        });

        return Bez(new Dictionary<string, object?>
        {
            ["@context"] = "https://schema.org",
            ["@type"] = new[] { "Organization", "OnlineStore" },
            ["@id"] = proizhod + "/#organization",
            ["name"] = nastroyki.Site.Name,
            ["alternateName"] = nastroyki.Site.AlternateName,
            ["legalName"] = organizaciya.LegalName,
            ["vatID"] = organizaciya.VatId,
            ["description"] = nastroyki.Site.Tagline,
            ["url"] = proizhod + "/",
            ["logo"] = organizaciya.LogoMediaAssetId is { } logo
                ? proizhod + MediaUrls.Za(logo)
                : null,
            ["email"] = organizaciya.Email,
            ["telephone"] = organizaciya.Phone,
            ["address"] = adres.Count > 1 ? adres : null,
            ["sameAs"] = organizaciya.SameAs.Count > 0 ? organizaciya.SameAs : null,
        });
    }

    /// <summary>
    /// `WebSite`, вързан към организацията. БЕЗ `SearchAction`: Google
    /// премахна документацията и архивира `nositelinkssearchbox` на
    /// 29 ноември 2024 г., защото функцията вече не съществува. Разметка за
    /// несъществуваща функционалност е работа, която не връща нищо.
    /// </summary>
    private static Dictionary<string, object?> Sayt(SeoSettings nastroyki, string proizhod) =>
        Bez(new Dictionary<string, object?>
        {
            ["@context"] = "https://schema.org",
            ["@type"] = "WebSite",
            ["@id"] = proizhod + "/#website",
            ["name"] = nastroyki.Site.Name,
            ["alternateName"] = nastroyki.Site.AlternateName,
            ["url"] = proizhod + "/",
            ["inLanguage"] = "bg-BG",
            ["publisher"] = new Dictionary<string, object?>
            {
                ["@id"] = proizhod + "/#organization",
            },
        });

    private static Dictionary<string, object?> Trohi(PageMeta meta, string proizhod) =>
        new()
        {
            ["@context"] = "https://schema.org",
            ["@type"] = "BreadcrumbList",
            ["itemListElement"] = meta.Breadcrumbs
                .Select((troha, nomer) => new Dictionary<string, object?>
                {
                    ["@type"] = "ListItem",
                    ["position"] = nomer + 1,
                    ["name"] = troha.Name,
                    ["item"] = proizhod + troha.Path,
                })
                .ToList(),
        };

    /// <summary>
    /// Маха празните стойности. Свойство с празен низ в разметката е по-лошо
    /// от липсващо: валидаторът го чете като твърдение, че го няма.
    /// </summary>
    private static Dictionary<string, object?> Bez(Dictionary<string, object?> danni)
    {
        foreach (var klyuch in danni
            .Where(dvoyka => dvoyka.Value is null
                || (dvoyka.Value is string tekst && string.IsNullOrWhiteSpace(tekst)))
            .Select(dvoyka => dvoyka.Key)
            .ToList())
        {
            danni.Remove(klyuch);
        }

        return danni;
    }
}
