using Pero.Application.Catalog;
using Pero.Application.Seo;

namespace Pero.Api.Seo;

/// <summary>
/// Всичко, което `<head>` на страницата иска, плюс семантичното тяло.
/// React го поема след това; без JavaScript страницата пак е читаема.
/// </summary>
public class SeoPage
{
    public string Title { get; init; } = string.Empty;

    public string Description { get; init; } = string.Empty;

    public string CanonicalUrl { get; init; } = string.Empty;

    public string SiteName { get; init; } = string.Empty;

    public string Heading { get; init; } = string.Empty;

    public string Intro { get; init; } = string.Empty;

    /// <summary>
    /// Готовата стойност на `meta robots` (решение Р54). Низ, не отметка:
    /// „noindex, follow“ и „noindex, nofollow“ са различни отговори и
    /// решението кое от двете е на домейна, не на изгледа.
    /// </summary>
    public string Robots { get; init; } = MetaRobotsDefault;

    public const string MetaRobotsDefault = "index, follow";

    /// <summary>
    /// Трохите. Рисуват се и като навигация в тялото, и като
    /// `BreadcrumbList` — двете трябва да казват едно и също.
    /// </summary>
    public IReadOnlyList<PageBreadcrumb> Breadcrumbs { get; init; } = [];

    /// <summary>
    /// Готови JSON-LD блокове. Етап 6 слага `Organization`/`OnlineStore`,
    /// `WebSite` и `BreadcrumbList`; Етап 7–8 добавят `CollectionPage` и
    /// `Product`.
    /// </summary>
    public List<string> JsonLd { get; init; } = [];

    /// <summary>
    /// Списъкът, когато страницата е каталожна (решение Р67). Пълен е:
    /// трохи, брой, филтри с броячи, карти, страници — всичко, което React
    /// после рисува втори път.
    ///
    /// Две рендирания на една страница е цената на т. 1.5 („HTML без
    /// JavaScript“) и на Р1. Данните обаче са ЕДНИ: и Razor изгледът, и
    /// React четат от `ICatalogService`, значи прегледът без JavaScript не
    /// може да показва друго.
    /// </summary>
    public CatalogListPage? Catalog { get; init; }

    /// <summary>
    /// Продуктът, когато страницата е продуктова (Етап 8.6). Същото правило
    /// като при <see cref="Catalog"/>: Razor и React четат от една услуга.
    ///
    /// Отделно поле, а не общо „съдържание“: двете са различни по форма и
    /// обвивката решава коя частица да рендира по това кое от двете е
    /// попълнено. Общо поле би значело проверка на тип в изгледа.
    /// </summary>
    public ProductPage? Product { get; init; }

    /// <summary>
    /// Алтернативите на страницата, която придружава 410 (Р79). Отделно от
    /// <see cref="Product"/>, защото свален продукт няма продуктова страница
    /// — има само път напред. Празен списък значи „няма друго в категорията“
    /// и тогава страницата води само към каталога.
    /// </summary>
    public IReadOnlyList<CatalogCard> Alternatives { get; init; } = [];

    /// <summary>
    /// `/blog` (5.2): статиите, лентата и филтрите. Същото правило като при
    /// <see cref="Catalog"/>: Razor и React четат от една услуга.
    /// </summary>
    public BlogListView? BlogList { get; init; }

    /// <summary>Статията (5.2): готовият HTML е същият, който получава React.</summary>
    public BlogArticleView? BlogArticle { get; init; }

    /// <summary>
    /// Пътят напред под заглавието, когато страницата няма съдържание —
    /// свалената статия (410) води към блога, не към празно тяло.
    /// </summary>
    public PageBreadcrumb? ReturnLink { get; init; }
}
