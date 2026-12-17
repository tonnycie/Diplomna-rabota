using Pero.Application.Common.Models;
using Pero.Domain.Catalog;

namespace Pero.Application.Catalog;

/// <summary>
/// Какво е поискал посетителят. Филтрите идват СУРОВИ от адреса — речник
/// ключ → стойност, точно както са в query string-а — и услугата ги
/// превежда. Причината да не са преведени в контролера: преводът иска
/// базата (кой slug е кой атрибут), а контролерите в този проект не я пипат.
/// </summary>
public class CatalogQuery
{
    public string? Sort { get; init; }

    public int Page { get; init; } = 1;

    /// <summary>Заявката при търсене. Празна при категорийна страница.</summary>
    public string? Search { get; init; }

    /// <summary>
    /// Ключовете от адреса, без `page`, `sort` и `q`. Непознат ключ НЕ се
    /// пренебрегва: услугата отказва с `catalog.unknown_filter`, защото тих
    /// отказ значи, че адресът обещава филтър, който страницата не прилага.
    /// </summary>
    public IReadOnlyDictionary<string, string?> Filters { get; init; } =
        new Dictionary<string, string?>();
}

/// <summary>
/// Публичното четене на каталога (решение Р60). Анонимно, отделно от
/// `/api/products`: панелът иска админски списък с състояние и наличност по
/// вариант, витрината иска КАРТИ. Един контролер за двете би значел или
/// админски полета в публичен отговор, или две форми в един метод.
///
/// Същата услуга рендира и Razor изгледа, и отговаря на React (Р67) — две
/// рендирания на една страница, но ЕДИН източник на данните. Инак прегледът
/// без JavaScript би показвал едно, а страницата с JavaScript — друго.
/// </summary>
public interface ICatalogService
{
    /// <summary>
    /// Категорийната страница по slug. Отказва с `catalog.category_not_found`
    /// за непозната или изключена категория, с `catalog.unknown_sort` и
    /// `catalog.unknown_filter` за адрес, който лъже.
    /// </summary>
    Task<Result<CatalogListPage>> CategoryAsync(
        string slug,
        CatalogQuery query,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Резултатите от търсене: същата форма, същата решетка, същите филтри.
    /// Търси в име, артикулен номер и кратко описание.
    /// </summary>
    Task<Result<CatalogListPage>> SearchAsync(
        CatalogQuery query,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Списъкът на една марка (решение Р83).
    ///
    /// Четирите обхвата — категория, марка, серия, таг — са ЕДИН списък с
    /// различна основа. Разделени на четири услуги, те биха се разминали при
    /// първия нов филтър, а посетителят вижда една и съща решетка.
    /// Отказва с `catalog.scope_not_found` за непозната или изключена марка.
    /// </summary>
    Task<Result<CatalogListPage>> BrandAsync(
        string slug,
        CatalogQuery query,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Списъкът на една серия. Серията стои ПОД марката си в адреса (Р20):
    /// „Sonnet“ сам не значи нищо, а slug-ът ѝ е уникален само в рамките на
    /// марката.
    /// </summary>
    Task<Result<CatalogListPage>> SeriesAsync(
        string brandSlug,
        string seriesSlug,
        CatalogQuery query,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Списъкът на един таг. Отрязъкът носи вида (`povod`, `poluchatel`,
    /// `profesiya`), защото един и същ slug може да значи повод и получател.
    /// </summary>
    Task<Result<CatalogListPage>> TagAsync(
        string vid,
        string slug,
        CatalogQuery query,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Подсказките за хедъра. Под <see cref="CatalogLimits.MinimumZnaciZaTarsene"/>
    /// знака връща празно, не всичко: заявка от две букви съвпада с половин
    /// каталог и подсказката става шум.
    /// </summary>
    Task<CatalogSuggestions> SuggestAsync(
        string? q,
        CancellationToken cancellationToken = default);

    /// <summary>Блоковете на началната страница с готови данни (Р59).</summary>
    Task<CatalogHome> HomeAsync(CancellationToken cancellationToken = default);
}
