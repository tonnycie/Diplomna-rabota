using Microsoft.EntityFrameworkCore;
using Pero.Application.Common.Interfaces;

namespace Pero.Api.Middleware;

/// <summary>
/// Сервира пренасочванията от `UrlRedirects` (Ф-10, Р23). Таблицата се пълни
/// от Етап 3 при всяка смяна на slug и от екрана в Етап 6.5 — дотук никой не
/// я четеше при заявка, тъй че старите адреси даваха 404 въпреки записания
/// ред.
///
/// Едно запитване по уникалния индекс `IX_UrlRedirects_FromPath` на заявка.
/// Първата версия пазеше цялата таблица в паметта за минута, но тогава ново
/// пренасочване влиза в сила до минута след записа — а човекът, който го е
/// въвел, отваря адреса веднага, за да провери. Точкова справка по индекс е
/// по-бърза от едно четене на страница от каталога.
/// </summary>
public class UrlRedirectMiddleware
{
    private static readonly string[] Sluzhebni =
        ["/api/", "/hangfire", "/swagger", "/dev/", "/health"];

    private readonly RequestDelegate _sledvasht;

    public UrlRedirectMiddleware(RequestDelegate sledvasht)
    {
        _sledvasht = sledvasht;
    }

    public async Task InvokeAsync(HttpContext context, IPeroDbContext baza)
    {
        if (!PodlezhiNaPrenasochvane(context.Request))
        {
            await _sledvasht(context);

            return;
        }

        // Адресите се пазят с малки букви и без крайна черта — така ги пише
        // писателят от Етап 3 и така ги нормализира екранът.
        var pat = context.Request.Path.Value!;
        var klyuch = pat.Length > 1 ? pat.TrimEnd('/').ToLowerInvariant() : pat;

        var cel = await baza.UrlRedirects
            .AsNoTracking()
            .Where(red => red.FromPath == klyuch)
            .Select(red => new { red.ToPath, red.StatusCode })
            .FirstOrDefaultAsync(context.RequestAborted);

        if (cel is null)
        {
            await _sledvasht(context);

            return;
        }

        // Параметрите остават: връзка от кампания носи `utm_` опашка, а
        // загубата ѝ значи загубено измерване.
        context.Response.StatusCode = cel.StatusCode;
        context.Response.Headers.Location = cel.ToPath + context.Request.QueryString;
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

        if (Sluzhebni.Any(sluzheben => pat.StartsWith(sluzheben, StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        // Адрес с разширение е файл, не страница: наборът на React и снимките
        // от Етап 7 минават оттук при всяко отваряне на витрината.
        var posleden = pat.LastIndexOf('/') + 1;

        return !pat[posleden..].Contains('.', StringComparison.Ordinal);
    }
}
