using Microsoft.AspNetCore.Mvc;
using Pero.Api.Seo;

namespace Pero.Api.Controllers;

/// <summary>
/// Рендира семантичен HTML за страниците на витрината (решение Р1).
/// Съдържанието в Етап 0 е временно — в следващите етапи идва от базата.
/// Трите страници със slug са с noindex, защото още няма истинско съдържание:
/// заглушка в индекса на Google е по-лошо от липсваща страница.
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
            title: "Писалки и аксесоари за писане",
            description: "Подбрани писалки, мастила и аксесоари за писане. "
                + "Доставка в цялата страна и подаръчно опаковане.",
            heading: "Перо",
            intro: "Магазин за хора, които още пишат на ръка.",
            cancellationToken: cancellationToken);

        return View("Shell", page);
    }

    [HttpGet("/produkt/{slug}")]
    public async Task<IActionResult> Product(string slug, CancellationToken cancellationToken)
    {
        var page = await _pages.BuildAsync(
            Request,
            title: "Продукт",
            description: "Страница на продукт.",
            heading: "Продукт",
            intro: $"Съдържанието за „{slug}“ идва в Етап 8.",
            noIndex: true,
            cancellationToken: cancellationToken);

        return View("Shell", page);
    }

    [HttpGet("/kategoriya/{slug}")]
    public async Task<IActionResult> Category(string slug, CancellationToken cancellationToken)
    {
        var page = await _pages.BuildAsync(
            Request,
            title: "Категория",
            description: "Категорийна страница.",
            heading: "Категория",
            intro: $"Съдържанието за „{slug}“ идва в Етап 7.",
            noIndex: true,
            cancellationToken: cancellationToken);

        return View("Shell", page);
    }

    [HttpGet("/blog/{slug}")]
    public async Task<IActionResult> Article(string slug, CancellationToken cancellationToken)
    {
        var page = await _pages.BuildAsync(
            Request,
            title: "Статия",
            description: "Статия от блога.",
            heading: "Статия",
            intro: $"Съдържанието за „{slug}“ идва в Етап 15.",
            noIndex: true,
            cancellationToken: cancellationToken);

        return View("Shell", page);
    }

    [HttpGet("/robots.txt")]
    public IActionResult Robots()
    {
        var origin = $"{Request.Scheme}://{Request.Host}";

        var text = $"""
            User-agent: *
            Allow: /

            Disallow: /api/
            Disallow: /hangfire
            Disallow: /swagger
            Disallow: /dev/

            Sitemap: {origin}/sitemap.xml
            """;

        return Content(text, "text/plain; charset=utf-8");
    }

    [HttpGet("/sitemap.xml")]
    public IActionResult Sitemap()
    {
        var origin = $"{Request.Scheme}://{Request.Host}";

        // Засега само началната страница. От Етап 15 се генерира от базата.
        var xml = $"""
            <?xml version="1.0" encoding="UTF-8"?>
            <urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">
              <url>
                <loc>{origin}/</loc>
              </url>
            </urlset>
            """;

        return Content(xml, "application/xml; charset=utf-8");
    }
}