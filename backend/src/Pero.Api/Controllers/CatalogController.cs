using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pero.Api.Catalog;
using Pero.Application.Catalog;
using Pero.Application.Common.Models;

namespace Pero.Api.Controllers;

/// <summary>
/// Публичното API на каталога (решение Р60). Анонимно: решетката, филтрите и
/// подсказките са за всеки посетител.
///
/// Отделно от `/api/products`, което остава под политика „служител“ и връща
/// друга форма — админски ред с състояние, наличност и варианти. Един
/// контролер за двете би значел или админски полета в публичен отговор, или
/// два различни отговора от един метод.
///
/// Филтрите НЕ са изброени като параметри: ключовете им са slug-ове на
/// атрибути и растат с всеки нов филтър (Р63). Затова целият query string се
/// подава на услугата, която знае кой ключ е атрибут и кой — не.
/// </summary>
[Route("api/catalog")]
[AllowAnonymous]
public class CatalogController : ApiControllerBase
{
    private readonly ICatalogService _katalog;
    private readonly IProductPageService _stranica;

    public CatalogController(ICatalogService katalog, IProductPageService stranica)
    {
        _katalog = katalog;
        _stranica = stranica;
    }

    /// <summary>
    /// Продуктовата страница с една заявка (Р74). `variant` е артикулният
    /// номер от адреса (Р75).
    ///
    /// Свалените от продажба връщат **410**, не 404 (Р41, Р79): 404 казва на
    /// търсачката „сгрешил си адреса“, а истината е „беше тук и няма да се
    /// върне“. Тялото пак е ProblemDetails — витрината рисува страницата с
    /// алтернативи от сървърното рендиране, не оттук.
    /// </summary>
    [HttpGet("product/{slug}")]
    public async Task<IActionResult> Product(
        string slug,
        [FromQuery] string? variant,
        CancellationToken cancellationToken)
    {
        var rezultat = await _stranica.PageAsync(slug, variant, cancellationToken);

        if (rezultat.Succeeded)
        {
            return Ok(rezultat.Value);
        }

        var sastoyanie = rezultat.Code switch
        {
            "catalog.product_withdrawn" => StatusCodes.Status410Gone,
            _ => StatusCodes.Status404NotFound,
        };

        return Fail(sastoyanie, rezultat.Code, rezultat.Error);
    }

    [HttpGet("category/{slug}")]
    public async Task<IActionResult> Category(string slug, CancellationToken cancellationToken)
    {
        return Otgovor(await _katalog.CategoryAsync(slug, Zayavka(), cancellationToken));
    }

    /// <summary>
    /// Трите други обхвата (Р83). Една и съща форма на отговора като
    /// категорията — витрината рисува същата решетка със същите филтри и не
    /// знае по какво е филтрирано.
    /// </summary>
    [HttpGet("brand/{slug}")]
    public async Task<IActionResult> Brand(string slug, CancellationToken cancellationToken)
    {
        return Otgovor(await _katalog.BrandAsync(slug, Zayavka(), cancellationToken));
    }

    [HttpGet("brand/{brandSlug}/{seriesSlug}")]
    public async Task<IActionResult> Series(
        string brandSlug,
        string seriesSlug,
        CancellationToken cancellationToken)
    {
        return Otgovor(
            await _katalog.SeriesAsync(brandSlug, seriesSlug, Zayavka(), cancellationToken));
    }

    [HttpGet("tag/{vid}/{slug}")]
    public async Task<IActionResult> Tag(
        string vid,
        string slug,
        CancellationToken cancellationToken)
    {
        return Otgovor(await _katalog.TagAsync(vid, slug, Zayavka(), cancellationToken));
    }

    [HttpGet("search")]
    public async Task<IActionResult> Search(
        [FromQuery] string? q,
        CancellationToken cancellationToken)
    {
        return Otgovor(await _katalog.SearchAsync(Zayavka(q), cancellationToken));
    }

    [HttpGet("suggest")]
    public async Task<IActionResult> Suggest(
        [FromQuery] string? q,
        CancellationToken cancellationToken)
    {
        return Ok(await _katalog.SuggestAsync(q, cancellationToken));
    }

    [HttpGet("home")]
    public async Task<IActionResult> Home(CancellationToken cancellationToken)
    {
        return Ok(await _katalog.HomeAsync(cancellationToken));
    }

    /// <summary>
    /// Четенето на заявката живее в <see cref="CatalogQueryFactory"/>, защото
    /// `SeoController` прави същото за сървърното рендиране — два преписа на
    /// това четене се разминават при първия нов параметър.
    /// </summary>
    private CatalogQuery Zayavka(string? q = null) =>
        CatalogQueryFactory.Ot(Request, q);

    /// <summary>
    /// Отказите на каталога по HTTP. Непозната категория е 404 — адресът го
    /// няма. Непозната подредба и непознат филтър са 400: адресът съществува,
    /// но параметърът му е невъзможен.
    /// </summary>
    private IActionResult Otgovor(Result<CatalogListPage> rezultat)
    {
        if (rezultat.Succeeded)
        {
            return Ok(rezultat.Value);
        }

        var sastoyanie = rezultat.Code is "catalog.category_not_found" or "catalog.scope_not_found"
            ? StatusCodes.Status404NotFound
            : StatusCodes.Status400BadRequest;

        return Fail(sastoyanie, rezultat.Code, rezultat.Error);
    }
}
