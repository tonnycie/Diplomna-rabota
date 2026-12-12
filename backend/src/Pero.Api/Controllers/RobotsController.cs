using Microsoft.AspNetCore.Mvc;
using Pero.Application.Seo;

namespace Pero.Api.Controllers;

/// <summary>
/// `/robots.txt` от настройките (решение Р53). Файлът е редактируем нарочно:
/// пренесен сайт идва със свои правила, а конкурентът държи
/// `noindex, nofollow` на всички категорийни страници — проверено на
/// 21.10.2026. Предпазителят срещу `Disallow: /` е при записа, в 6.2.
/// </summary>
public class RobotsController : Controller
{
    private readonly ISeoSettingsService _seo;

    public RobotsController(ISeoSettingsService seo)
    {
        _seo = seo;
    }

    [HttpGet("/robots.txt")]
    public async Task<IActionResult> Robots(CancellationToken cancellationToken)
    {
        var nastroyki = await _seo.GetAsync(cancellationToken);

        var proizhod = string.IsNullOrWhiteSpace(nastroyki.Site.CanonicalOrigin)
            ? $"{Request.Scheme}://{Request.Host}"
            : nastroyki.Site.CanonicalOrigin.TrimEnd('/');

        // Редът със картата се добавя тук, а не се пази в текста: адресът ѝ
        // се сменя заедно с произхода, а човек, който пренапише файла, не
        // бива да може да скрие картата, без да иска.
        var tekst = nastroyki.RobotsTxt.TrimEnd() + "\n\nSitemap: " + proizhod + "/sitemap.xml\n";

        return Content(tekst, "text/plain; charset=utf-8");
    }
}
