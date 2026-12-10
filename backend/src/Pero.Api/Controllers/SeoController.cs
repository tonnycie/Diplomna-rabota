using Microsoft.AspNetCore.Mvc;
using Pero.Api.Seo;
using Pero.Application.Seo;
using Pero.Domain.Seo;

namespace Pero.Api.Controllers;

/// <summary>
/// Рендира семантичен HTML за страниците на витрината (решение Р1).
///
/// От Етап 6.4 съдържанието идва от базата: заглавието и описанието от
/// шаблоните или от своето мета поле, каноничният адрес от маршрута,
/// `meta robots` от състоянието на записа. Самите страници — списъци, филтри,
/// галерия, цена — се рисуват от Етап 7 нататък; тук се нарежда главата им.
///
/// Чернова и скрит запис НЕ дават 404: адресът им връща страница с `noindex`,
/// за да може човекът да я види, преди да публикува. Адресът на свален от
/// продажба продукт връща 410 заедно с продуктовата страница в Етап 8 (Р41).
/// </summary>
public class SeoController : Controller
{
    private readonly SeoPageFactory _pages;

    public SeoController(SeoPageFactory pages)
    {
        _pages = pages;
    }

    [HttpGet("/")]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var page = await _pages.BuildAsync(
            Request,
            SeoPageKind.Home,
            PageSelector.PoId(null),
            intro: "Магазин за хора, които още пишат на ръка.",
            cancellationToken: cancellationToken);

        return Stranica(page);
    }

    [HttpGet("/produkt/{slug}")]
    public async Task<IActionResult> Product(string slug, CancellationToken cancellationToken) =>
        Stranica(await _pages.BuildAsync(
            Request, SeoPageKind.Product, PageSelector.PoAdres(slug),
            cancellationToken: cancellationToken));

    [HttpGet("/kategoriya/{slug}")]
    public async Task<IActionResult> Category(string slug, CancellationToken cancellationToken) =>
        Stranica(await _pages.BuildAsync(
            Request, SeoPageKind.Category, PageSelector.PoAdres(slug),
            cancellationToken: cancellationToken));

    [HttpGet("/marka/{slug}")]
    public async Task<IActionResult> Brand(string slug, CancellationToken cancellationToken) =>
        Stranica(await _pages.BuildAsync(
            Request, SeoPageKind.Brand, PageSelector.PoAdres(slug),
            cancellationToken: cancellationToken));

    /// <summary>
    /// Серията стои под марката си в адреса: „Sonnet“ сам не значи нищо, а
    /// slug-ът ѝ е уникален само в рамките на марката.
    /// </summary>
    [HttpGet("/marka/{brandSlug}/{slug}")]
    public async Task<IActionResult> Series(
        string brandSlug,
        string slug,
        CancellationToken cancellationToken) =>
        Stranica(await _pages.BuildAsync(
            Request, SeoPageKind.Series, PageSelector.PoAdres(slug, brandSlug),
            cancellationToken: cancellationToken));

    /// <summary>
    /// Отрезъкът носи вида на тага (`povod`, `poluchatel`, `profesiya`):
    /// един и същ slug може да значи повод и получател.
    /// </summary>
    [HttpGet("/podaraci/{vid}/{slug}")]
    public async Task<IActionResult> Tag(
        string vid,
        string slug,
        CancellationToken cancellationToken) =>
        Stranica(await _pages.BuildAsync(
            Request, SeoPageKind.Tag, PageSelector.PoAdres(slug, vid),
            cancellationToken: cancellationToken));

    /// <summary>
    /// Блогът идва в Етап 15. Дотогава адресът дава заглушка с `noindex`:
    /// празна страница в индекса на Google е по-лошо от липсваща.
    /// </summary>
    [HttpGet("/blog/{slug}")]
    public async Task<IActionResult> Article(string slug, CancellationToken cancellationToken)
    {
        var page = await _pages.ZaglushkaAsync(
            Request,
            title: "Статия",
            description: "Статия от блога.",
            heading: "Статия",
            intro: $"Съдържанието за „{slug}“ идва в Етап 15.",
            cancellationToken: cancellationToken);

        return View("Shell", page);
    }

    private IActionResult Stranica(SeoPage? page) =>
        page is null ? NotFound() : View("Shell", page);
}
