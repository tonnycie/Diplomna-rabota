using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Pero.Application.Seo;

namespace Pero.Api.Controllers;

/// <summary>
/// Картата на сайта. Отделен контролер от `SeoController`: онзи рендира HTML
/// за човек, този дава XML за търсачка, и двете неща се четат по-лесно, когато
/// не стоят в един файл.
///
/// Без политика — картата е публична по предназначение.
/// </summary>
public class SitemapController : Controller
{
    private const string VidNaSadarzhanieto = "application/xml; charset=utf-8";

    private readonly ISitemapService _karta;
    private readonly SitemapOptions _opcii;

    public SitemapController(ISitemapService karta, IOptions<SitemapOptions> opcii)
    {
        _karta = karta;
        _opcii = opcii.Value;
    }

    [HttpGet("/sitemap.xml")]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var xml = await _karta.IndexAsync(Proizhod(), cancellationToken);

        return Karta(xml);
    }

    [HttpGet("/sitemap-{chast}.xml")]
    public async Task<IActionResult> Chast(string chast, CancellationToken cancellationToken)
    {
        var rezultat = await _karta.ChastAsync(chast, Proizhod(), cancellationToken);

        // Непозната част е 404, не празна карта: празният файл казва на
        // търсачката, че тези адреси ги няма, а те просто са другаде.
        return rezultat.Succeeded ? Karta(rezultat.Value!) : NotFound();
    }

    /// <summary>
    /// Адресът, по който е дошла заявката. Служи само ако настройката за
    /// каноничния произход е празна.
    /// </summary>
    private string Proizhod() => $"{Request.Scheme}://{Request.Host}";

    private ContentResult Karta(string xml)
    {
        if (_opcii.CacheMinutes > 0)
        {
            // Същият срок, с който се пази и в паметта: няма смисъл посредник
            // да я държи по-дълго от нас.
            Response.Headers.CacheControl =
                $"public, max-age={_opcii.CacheMinutes * 60}";
        }

        return Content(xml, VidNaSadarzhanieto);
    }
}
