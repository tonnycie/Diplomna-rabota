namespace Pero.Application.Seo;

/// <summary>
/// Коя страница търсим: по ид (прегледът от панела), по адрес (витрината) или
/// „първата налична“ (прегледът, преди човекът да е избрал запис).
///
/// По адрес НЕ се филтрира по състояние нарочно: черновата има адрес и той
/// трябва да връща страница с `noindex`, а не да се прави, че я няма. Инак
/// човекът не може да види какво е направил, преди да публикува.
/// </summary>
public readonly record struct PageSelector(Guid? Id, string? Slug, string? ParentSlug)
{
    public static PageSelector PoId(Guid? id) => new(id, null, null);

    public static PageSelector PoAdres(string slug, string? roditel = null) =>
        new(null, slug, roditel);
}

/// <summary>
/// Адресът, по който е дошла заявката. Параметрите решават две неща наведнъж:
/// каноничния адрес (само `page` остава) и `meta robots` (филтрирана страница
/// носи `noindex, follow`).
/// </summary>
public sealed record PageAddress(
    string RequestOrigin,
    string Path,
    IReadOnlyList<KeyValuePair<string, string?>> Query)
{
    public static PageAddress Za(string proizhod, string pat) => new(proizhod, pat, []);
}

public sealed record PageBreadcrumb(string Name, string Path);

/// <summary>
/// Всичко, което `<head>` на витрината иска за една страница. Сглобява се от
/// същите данни, от които панелът прави прегледа — инак прегледът би показвал
/// едно, а страницата друго.
/// </summary>
public sealed record PageMeta(
    string Kind,
    Guid? Id,
    string Name,
    string Title,
    string Description,
    string CanonicalUrl,
    string Robots,
    bool Published,
    IReadOnlyList<PageBreadcrumb> Breadcrumbs);
