using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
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

    public CatalogController(ICatalogService katalog)
    {
        _katalog = katalog;
    }

    [HttpGet("category/{slug}")]
    public async Task<IActionResult> Category(string slug, CancellationToken cancellationToken)
    {
        return Otgovor(await _katalog.CategoryAsync(slug, Zayavka(), cancellationToken));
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
    /// Сглобява заявката от адреса. `page`, `sort` и `q` се четат поименно;
    /// всичко останало минава като филтър, включително `cena`.
    ///
    /// Повторен параметър (`?cvyat=cheren&amp;cvyat=sin`) идва слепен със
    /// запетая от `StringValues` — тоест същият вид, който Р63 чака.
    /// </summary>
    private CatalogQuery Zayavka(string? q = null)
    {
        var filtri = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);

        foreach (var dvoyka in Request.Query)
        {
            if (dvoyka.Key is "page" or "sort" or "q")
            {
                continue;
            }

            filtri[dvoyka.Key] = dvoyka.Value.ToString();
        }

        var stranica = int.TryParse(Request.Query["page"], out var nomer) && nomer > 0
            ? nomer
            : 1;

        return new CatalogQuery
        {
            Sort = Request.Query["sort"],
            Page = stranica,
            Search = q,
            Filters = filtri,
        };
    }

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

        var sastoyanie = rezultat.Code == "catalog.category_not_found"
            ? StatusCodes.Status404NotFound
            : StatusCodes.Status400BadRequest;

        return Fail(sastoyanie, rezultat.Code, rezultat.Error);
    }
}
