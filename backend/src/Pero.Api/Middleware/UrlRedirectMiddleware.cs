using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Pero.Application.Common.Interfaces;
using Pero.Application.Seo;

namespace Pero.Api.Middleware;

/// <summary>
/// Сервира пренасочванията от `UrlRedirects` (Ф-10, Р23). Таблицата се пълни
/// от Етап 3 при всяка смяна на slug и от екрана в Етап 6.5 — дотук никой не
/// я четеше при заявка, тъй че старите адреси даваха 404 въпреки записания
/// ред.
///
/// Цялата таблица влиза в паметта наведнъж и се подновява по изтичане:
/// редовете са десетки до няколко хиляди, докато адресите, които ги няма, са
/// неограничено много — запитване по адрес би значело обръщение към базата за
/// всяко обхождане от робот.
/// </summary>
public class UrlRedirectMiddleware
{
    private const string Klyuch = "prenasochvaniya";

    private static readonly string[] Sluzhebni =
        ["/api/", "/hangfire", "/swagger", "/dev/", "/health"];

    private readonly RequestDelegate _sledvasht;

    public UrlRedirectMiddleware(RequestDelegate sledvasht)
    {
        _sledvasht = sledvasht;
    }

    public async Task InvokeAsync(
        HttpContext context,
        IPeroDbContext baza,
        IMemoryCache kesh,
        IOptions<RedirectOptions> opcii)
    {
        if (!PodlezhiNaPrenasochvane(context.Request))
        {
            await _sledvasht(context);

            return;
        }

        var karta = await KartaAsync(baza, kesh, opcii.Value, context.RequestAborted);

        // Адресите се пазят с малки букви и без крайна черта — така ги пише
        // писателят от Етап 3 и така ги нормализира екранът.
        var pat = context.Request.Path.Value!;
        var klyuch = pat.Length > 1 ? pat.TrimEnd('/').ToLowerInvariant() : pat;

        if (!karta.TryGetValue(klyuch, out var cel))
        {
            await _sledvasht(context);

            return;
        }

        // Параметрите остават: връзка от кампания носи `utm_` опашка, а
        // загубата ѝ значи загубено измерване.
        var adres = cel.ToPath + context.Request.QueryString;

        context.Response.StatusCode = cel.StatusCode;
        context.Response.Headers.Location = adres;
    }

    private static bool PodlezhiNaPrenasochvane(HttpRequest request)
    {
        if (!HttpMethods.IsGet(request.Method) && !HttpMethods.IsHead(request.Method))
        {
            return false;
        }

        var pat = request.Path.Value;

        if (string.IsNullOrEmpty(pat) || pat == "/")
        {
            return false;
        }

        return !Sluzhebni.Any(sluzheben =>
            pat.StartsWith(sluzheben, StringComparison.OrdinalIgnoreCase));
    }

    private static async Task<Dictionary<string, (string ToPath, int StatusCode)>> KartaAsync(
        IPeroDbContext baza,
        IMemoryCache kesh,
        RedirectOptions opcii,
        CancellationToken cancellationToken)
    {
        if (opcii.CacheSeconds > 0
            && kesh.TryGetValue(Klyuch, out Dictionary<string, (string, int)>? gotova)
            && gotova is not null)
        {
            return gotova;
        }

        var redove = await baza.UrlRedirects
            .AsNoTracking()
            .Select(red => new { red.FromPath, red.ToPath, red.StatusCode })
            .ToListAsync(cancellationToken);

        var karta = redove.ToDictionary(
            red => red.FromPath,
            red => (red.ToPath, red.StatusCode),
            StringComparer.Ordinal);

        if (opcii.CacheSeconds > 0)
        {
            kesh.Set(Klyuch, karta, TimeSpan.FromSeconds(opcii.CacheSeconds));
        }

        return karta;
    }
}
