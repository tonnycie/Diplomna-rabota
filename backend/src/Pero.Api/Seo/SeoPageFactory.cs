using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;
using Pero.Application.Catalog;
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
        CatalogListPage? katalog = null,
        ProductPage? produkt = null,
        BlogArticleView? statiya = null,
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
            JsonLd = Razmetka(nastroyki, meta, Proizhod(request), katalog, produkt),
            Catalog = katalog,
            Product = produkt,
            BlogArticle = statiya,
        };
    }

    /// <summary>
    /// `/blog` (5.2). Няма шаблон в SEO настройките: заглавието е „Блог — {име на
    /// магазина}“, `robots` е по общото правило (филтрираният списък е
    /// `noindex, follow`), каноничният адрес задържа само страницата.
    /// </summary>
    public async Task<SeoPage> BlogAsync(
        HttpRequest request,
        BlogListView blog,
        CancellationToken cancellationToken = default)
    {
        var nastroyki = await _seo.GetAsync(cancellationToken);
        var proizhod = Proizhod(request);
        var parametri = Parametri(request);
        var kanonichen = string.IsNullOrWhiteSpace(nastroyki.Site.CanonicalOrigin)
            ? proizhod
            : nastroyki.Site.CanonicalOrigin;

        var meta = new PageMeta(
            "Blog",
            null,
            "Блог",
            $"Блог — {nastroyki.Site.Name}",
            blog.Intro,
            CanonicalUrl.Palen(kanonichen, request.Path, parametri),
            MetaRobots.Reshi(new SeoRobotsFacts(
                true,
                CanonicalUrl.Filtriran(parametri),
                nastroyki.IndexDrafts,
                nastroyki.IndexFiltered)),
            true,
            [new PageBreadcrumb("Начало", "/"), new PageBreadcrumb("Блог", PublicPaths.Blog)]);

        return new SeoPage
        {
            Title = meta.Title,
            Description = meta.Description,
            CanonicalUrl = meta.CanonicalUrl,
            SiteName = nastroyki.Site.Name,
            Heading = meta.Name,
            Intro = blog.Intro,
            Robots = meta.Robots,
            Breadcrumbs = meta.Breadcrumbs,
            JsonLd = Razmetka(nastroyki, meta, proizhod),
            BlogList = blog,
        };
    }

    /// <summary>
    /// Свалената статия (5.2): придружава 410 като при продукта (Р79) — статусът
    /// е за търсачката, връзката към блога е за човека.
    /// </summary>
    public async Task<SeoPage> SvalenaStatiyaAsync(
        HttpRequest request,
        CancellationToken cancellationToken = default)
    {
        var nastroyki = await _seo.GetAsync(cancellationToken);

        return new SeoPage
        {
            Title = $"Статията вече я няма — {nastroyki.Site.Name}",
            Description = "Тази статия е свалена от блога.",
            CanonicalUrl = CanonicalUrl.Palen(Proizhod(request), request.Path, []),
            SiteName = nastroyki.Site.Name,
            Heading = "Тази статия вече я няма",
            Intro = "Свалихме я от блога. Другите статии са на мястото си.",
            Robots = MetaRobots.NoIndexFollow,
            ReturnLink = new PageBreadcrumb("Към блога", PublicPaths.Blog),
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

    /// <summary>
    /// Страницата с резултати от търсене. Няма запис в базата, значи няма и
    /// мета полета: заглавието се сглобява от заявката.
    ///
    /// `noindex, follow` е НАРОЧЕН и не е предпазител, който някой може да
    /// обърне: страница с резултати е друг изглед на каталога, тоест
    /// дублирано съдържание. `follow` остава, за да стигат връзките до
    /// продуктите.
    /// </summary>
    public async Task<SeoPage> TarseneAsync(
        HttpRequest request,
        string zayavka,
        CatalogListPage? katalog,
        CancellationToken cancellationToken = default)
    {
        var nastroyki = await _seo.GetAsync(cancellationToken);
        var proizhod = Proizhod(request);

        var zaglavie = string.IsNullOrWhiteSpace(zayavka)
            ? $"Търсене — {nastroyki.Site.Name}"
            : $"„{zayavka}“ — търсене в {nastroyki.Site.Name}";

        var opisanie = string.IsNullOrWhiteSpace(zayavka)
            ? "Търсене в магазина."
            : $"Резултати за „{zayavka}“.";

        return new SeoPage
        {
            Title = zaglavie,
            Description = opisanie,
            CanonicalUrl = CanonicalUrl.Palen(proizhod, request.Path, Parametri(request)),
            SiteName = nastroyki.Site.Name,
            Heading = string.IsNullOrWhiteSpace(zayavka) ? "Търсене" : $"Резултати за „{zayavka}“",
            Robots = MetaRobots.NoIndexFollow,
            Catalog = katalog,
        };
    }

    /// <summary>
    /// Страницата на свален от продажба продукт (Р41, Р79). Придружава 410,
    /// не го замества: статусът казва на търсачката „няма да се върне“,
    /// страницата казва на човека къде да отиде.
    ///
    /// `noindex, follow` — няма смисъл да се индексира, но връзките от нея
    /// водят нанякъде и роботът трябва да ги мине.
    /// </summary>
    public async Task<SeoPage> SvalenAsync(
        HttpRequest request,
        IReadOnlyList<CatalogCard> alternativi,
        CancellationToken cancellationToken = default)
    {
        var nastroyki = await _seo.GetAsync(cancellationToken);
        var proizhod = Proizhod(request);

        return new SeoPage
        {
            Title = $"Продуктът вече не се продава — {nastroyki.Site.Name}",
            Description = "Този продукт е свален от продажба.",
            CanonicalUrl = CanonicalUrl.Palen(proizhod, request.Path, []),
            SiteName = nastroyki.Site.Name,
            Heading = "Този продукт вече не се продава",

            // Уводът зависи от това ИМА ЛИ накъде: „вижте какво друго“ под
            // празна страница е обещание, което страницата не изпълнява.
            Intro = alternativi.Count == 0
                ? "Свалихме го от продажба. Разгледайте каталога."
                : "Свалихме го от продажба. Ето какво друго предлагаме.",

            Robots = MetaRobots.NoIndexFollow,
            Alternatives = alternativi,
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

    private static List<string> Razmetka(
        SeoSettings nastroyki,
        PageMeta meta,
        string proizhod,
        CatalogListPage? katalog = null,
        ProductPage? produkt = null)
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

        // `CollectionPage` с `ItemList` вътре (критерий 11). Списъкът носи
        // позиция, адрес и име — не цена и наличност: те са свойства на
        // `Product`, а `Product` живее на продуктовата страница (Етап 8).
        // Цена в списъка, която не е вързана за оферта, е точно онова, за
        // което валидаторът на Google се оплаква.
        if (katalog is not null)
        {
            blokove.Add(JsonSerializer.Serialize(
                Kolekciya(meta, katalog, kanonichen),
                JsonOptions));
        }

        if (produkt is not null)
        {
            blokove.Add(JsonSerializer.Serialize(
                Produktat(produkt, kanonichen),
                JsonOptions));
        }

        return blokove;
    }

    /// <summary>
    /// Разметката на продукта (критерий 9).
    ///
    /// **`AggregateOffer` при диапазон, `Offer` при една цена.** Продукт с
    /// три варианта на различни цени НЕ е една оферта: Google показва
    /// „от 100 €“ само ако разметката казва същото. Един `Offer` с цената на
    /// избрания вариант би обещал тази цена за всеки вариант.
    ///
    /// Цената е в ЕВРО, защото в него се пази (Р48). Двойното обозначаване е
    /// изискване към показването, не към разметката, и лев в `priceCurrency`
    /// би значел, че магазинът продава на две различни цени.
    ///
    /// Без `aggregateRating` и без `review`: отзивите идват в Етап 16, а
    /// оценка без отзиви е точно онова, за което валидаторът се оплаква.
    /// </summary>
    private static Dictionary<string, object?> Produktat(ProductPage produkt, string proizhod)
    {
        var adres = proizhod + produkt.Url;
        var nalichnost = produkt.AnyInStock
            ? "https://schema.org/InStock"
            : "https://schema.org/OutOfStock";

        object? oferta = null;

        if (produkt.MinPrice is { } min && produkt.MaxPrice is { } max)
        {
            oferta = min == max
                ? Bez(new Dictionary<string, object?>
                {
                    ["@type"] = "Offer",
                    ["url"] = adres,
                    ["price"] = min,
                    ["priceCurrency"] = "EUR",
                    ["availability"] = nalichnost,
                    ["sku"] = produkt.Variant?.Sku,
                })
                : new Dictionary<string, object?>
                {
                    ["@type"] = "AggregateOffer",
                    ["url"] = adres,
                    ["lowPrice"] = min,
                    ["highPrice"] = max,
                    ["priceCurrency"] = "EUR",
                    ["offerCount"] = produkt.Axes.Count == 0 ? 1 : produkt.Axes
                        .Select(os => os.Values.Count)
                        .Aggregate(1, (sbor, broy) => sbor * broy),
                    ["availability"] = nalichnost,
                };
        }

        return Bez(new Dictionary<string, object?>
        {
            ["@context"] = "https://schema.org",
            ["@type"] = "Product",
            ["@id"] = adres + "#product",
            ["url"] = adres,
            ["name"] = produkt.Name,
            ["description"] = produkt.ShortDescriptionText,
            ["sku"] = produkt.Variant?.Sku,

            // От същия вариант като номера (Р210). `Bez` маха празните: баркод,
            // който го няма, не се обявява.
            ["gtin"] = produkt.Variant?.Gtin,
            ["mpn"] = produkt.Variant?.Mpn,
            ["brand"] = string.IsNullOrWhiteSpace(produkt.BrandName)
                ? null
                : new Dictionary<string, object?>
                {
                    ["@type"] = "Brand",
                    ["name"] = produkt.BrandName,
                },
            ["image"] = produkt.Gallery
                .Select(snimka => $"{proizhod}/media/{snimka.MediaAssetId}/gallery")
                .ToList(),
            ["offers"] = oferta,
        });
    }

    /// <summary>
    /// Разметката на списъка. `numberOfItems` е броят на ТАЗИ страница, не
    /// общият: ItemList описва каквото страницата показва, а 186 елемента в
    /// списък с 48 реда е твърдение, което самата страница опровергава.
    /// </summary>
    private static Dictionary<string, object?> Kolekciya(
        PageMeta meta,
        CatalogListPage katalog,
        string proizhod) =>
        new()
        {
            ["@context"] = "https://schema.org",
            ["@type"] = "CollectionPage",
            ["@id"] = meta.CanonicalUrl + "#collection",
            ["url"] = meta.CanonicalUrl,
            ["name"] = meta.Name,
            ["isPartOf"] = new Dictionary<string, object?>
            {
                ["@id"] = proizhod + "/#website",
            },
            ["mainEntity"] = new Dictionary<string, object?>
            {
                ["@type"] = "ItemList",
                ["numberOfItems"] = katalog.Items.Count,
                ["itemListElement"] = katalog.Items
                    .Select((karta, nomer) => new Dictionary<string, object?>
                    {
                        ["@type"] = "ListItem",

                        // Позицията е в целия списък, не в страницата: на
                        // страница 2 първият продукт е 49-и, а не първи.
                        ["position"] = ((katalog.Page - 1) * katalog.PageSize) + nomer + 1,
                        ["url"] = proizhod + karta.Url,
                        ["name"] = karta.Name,
                    })
                    .ToList(),
            },
        };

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
