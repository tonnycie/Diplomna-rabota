namespace Pero.Api.Seo;

/// <summary>
/// Всичко, което сървърът слага в главата и в семантичното тяло на страницата.
/// React го поема след това; без JavaScript страницата пак е четима.
/// </summary>
public class SeoPage
{
    public string Title { get; init; } = string.Empty;

    public string Description { get; init; } = string.Empty;

    public string CanonicalUrl { get; init; } = string.Empty;

    public string SiteName { get; init; } = string.Empty;

    public string Heading { get; init; } = string.Empty;

    public string Intro { get; init; } = string.Empty;

    public bool NoIndex { get; init; }

    /// <summary>
    /// Готови JSON-LD блокове. Етап 0 слага само Organization; следващите
    /// добавят Product, BreadcrumbList, Article, FAQPage.
    /// </summary>
    public List<string> JsonLd { get; init; } = [];
}