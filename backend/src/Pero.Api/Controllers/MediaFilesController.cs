using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;
using Pero.Application.Media;
using Pero.Domain.Media;

namespace Pero.Api.Controllers;

/// <summary>
/// Отдаване на качените файлове. Отделен контролер от библиотеката, защото
/// прави нещо съвсем друго: тук няма вход, няма JSON и няма политика —
/// снимките на витрината трябва да се виждат от всеки.
///
/// Решение Р14: хранилището е извън wwwroot и файловете минават през този
/// контролер. Пътят на диска се чете от базата по ид, значи в адреса няма
/// нищо, което да се обхожда: „/media/../../appsettings.json“ не е ид.
/// </summary>
[Route("media")]
[AllowAnonymous]
public class MediaFilesController : ApiControllerBase
{
    private readonly IMediaService _media;

    public MediaFilesController(IMediaService media)
    {
        _media = media;
    }

    [HttpGet("{id:guid}")]
    public Task<IActionResult> Original(Guid id, CancellationToken cancellationToken) =>
        Day(id, variant: null, cancellationToken);

    /// <summary>
    /// Версия по име. Без ограничение с регулярен израз на маршрута нарочно:
    /// то би повторило списъка с варианти на второ място и щеше да се
    /// разминава с `MediaVariants` при всяка промяна. Непознатото име излиза
    /// като 404 от услугата, а познато, което за тази снимка не е правено, дава
    /// последната направена версия (Р184).
    /// </summary>
    [HttpGet("{id:guid}/{variant}")]
    public Task<IActionResult> Rendition(
        Guid id,
        string variant,
        CancellationToken cancellationToken) =>
        Day(id, variant, cancellationToken);

    private async Task<IActionResult> Day(
        Guid id,
        string? variant,
        CancellationToken cancellationToken)
    {
        var rezultat = await _media.OpenAsync(id, variant, cancellationToken);

        if (!rezultat.Succeeded)
        {
            return Fail(StatusCodes.Status404NotFound, rezultat.Code, rezultat.Error);
        }

        var fayl = rezultat.Value!;

        // Съдържанието на даден адрес не се променя никога: всяка промяна на
        // снимката е ново качване с нов хеш и ново ид. Затова „immutable“ и
        // година напред — браузърът спира да пита повторно.
        Response.Headers.CacheControl = $"public, max-age={MediaCache.MaxAgeSeconds}, immutable";

        // Файловете са чужди по произход. Без това заглавие SVG или HTML,
        // промъкнат с подпис на снимка, би се изпълнил в домейна на сайта.
        Response.Headers["X-Content-Type-Options"] = "nosniff";

        if (fayl.Kind == MediaKind.Document)
        {
            // Документът се отваря в раздела, а името му се вижда при запазване
            // (Р183). `SetHttpFileName` праща и `filename*`: без него името с
            // кирилица пристига като въпросителни.
            var razpolozhenie = new ContentDispositionHeaderValue("inline");

            razpolozhenie.SetHttpFileName(fayl.FileName);

            Response.Headers.ContentDisposition = razpolozhenie.ToString();
        }

        return File(
            fayl.Content,
            fayl.ContentType,
            lastModified: fayl.LastModified,
            entityTag: new EntityTagHeaderValue(fayl.ETag),
            enableRangeProcessing: true);
    }
}
