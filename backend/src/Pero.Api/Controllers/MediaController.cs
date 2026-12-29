using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pero.Application.Common.Models;
using Pero.Application.Media;
using Pero.Domain.Common;
using Pero.Domain.Media;

namespace Pero.Api.Controllers;

/// <summary>
/// Медийната библиотека (Ф1.3). Политиката е „служител“ — обединението на
/// „каталог“ и „съдържание“: снимки искат и продуктът, и блог статията.
/// </summary>
[Route("api/media")]
[Authorize(Policy = Policies.Staff)]
public class MediaController : ApiControllerBase
{
    private readonly IMediaService _media;

    public MediaController(IMediaService media)
    {
        _media = media;
    }

    [HttpGet]
    public async Task<IActionResult> Search(
        [FromQuery] MediaQuery query,
        CancellationToken cancellationToken) =>
        Ok(await _media.SearchAsync(query, cancellationToken));

    /// <summary>
    /// Месеците, в които има файлове (Р226): пълнят филтъра по дата в
    /// прозореца за файлове. Преди `{id:guid}` по ред на четене, но не се
    /// бият: „months“ не е Guid.
    /// </summary>
    [HttpGet("months")]
    public async Task<IActionResult> Months(CancellationToken cancellationToken) =>
        Ok(await _media.MonthsAsync(cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken) =>
        Otgovor(await _media.GetAsync(id, cancellationToken));

    /// <summary>
    /// Качване на един файл. Таванът е и тук, не само в настройките на
    /// сървъра: без него петнайсетте мегабайта се проверяват едва след като
    /// целият файл е пристигнал.
    ///
    /// `spin=true` е качване от 360 поп-ъпа: същият запис в библиотеката, но
    /// файловете стоят в под-папката `360`. Флаг на същата крайна точка, не
    /// отделна: всичко друго по качването е едно и също.
    /// </summary>
    [HttpPost]
    [RequestSizeLimit(MediaLimits.MaxFileBytes)]
    public async Task<IActionResult> Upload(
        IFormFile? file,
        [FromQuery] bool spin,
        CancellationToken cancellationToken)
    {
        if (file is null)
        {
            return Fail(
                StatusCodes.Status400BadRequest,
                "media.no_file",
                "Няма прикачен файл. Полето се казва „file“.");
        }

        await using var sadarzhanie = file.OpenReadStream();

        var rezultat = await _media.UploadAsync(
            new MediaUpload(file.FileName, file.Length, sadarzhanie, spin),
            cancellationToken);

        if (!rezultat.Succeeded)
        {
            return Fail(Status(rezultat.Code), rezultat.Code, rezultat.Error);
        }

        var stoynost = rezultat.Value!;

        // 200, а не 201, когато файлът вече е бил в библиотеката: нищо не е
        // създадено. Панелът различава двата случая и казва „този файл вече е
        // качен“, вместо да рисува втора плочка за същата снимка.
        if (stoynost.AlreadyExisted)
        {
            return Ok(stoynost);
        }

        return CreatedAtAction(nameof(Get), new { id = stoynost.Media.Id }, stoynost);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(
        Guid id,
        MediaUpdateRequest request,
        CancellationToken cancellationToken) =>
        Otgovor(await _media.UpdateAsync(id, request, cancellationToken));

    /// <summary>
    /// Изтриването иска „каталог“, не само „служител“: то маха файла за всички,
    /// включително от продуктови страници, които редакторът не вижда и не
    /// може да провери.
    ///
    /// Атрибутът на метода се НАТРУПВА върху този на класа — двата са „И“.
    /// Тук това е точно каквото трябва, защото „каталог“ е подмножество на
    /// „служител“: управител минава и двете, редактор минава само първото.
    /// </summary>
    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Policies.Catalog)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken) =>
        BezSadarzhanie(await _media.DeleteAsync(id, cancellationToken));

    private IActionResult Otgovor<T>(Result<T> rezultat) => rezultat.Succeeded
        ? Ok(rezultat.Value)
        : Fail(Status(rezultat.Code), rezultat.Code, rezultat.Error);

    private IActionResult BezSadarzhanie(Result<bool> rezultat) => rezultat.Succeeded
        ? NoContent()
        : Fail(Status(rezultat.Code), rezultat.Code, rezultat.Error);

    private static int Status(string? code) => code switch
    {
        "media.not_found" => StatusCodes.Status404NotFound,

        // 409: файлът го има, но нещо в магазина сочи към него (Р189).
        "media.in_use" => StatusCodes.Status409Conflict,

        // 413: заявката е валидна, но е прекалено голяма. Отделен код от 400,
        // защото панелът казва различно нещо — „намали файла“, не „поправи
        // полето“.
        "media.too_large" => StatusCodes.Status413PayloadTooLarge,

        // 415: типът на съдържанието не се поддържа. Пак не е 400 — няма
        // грешно попълнено поле, файлът просто не е в приет формат.
        "media.unsupported_type" => StatusCodes.Status415UnsupportedMediaType,

        _ => StatusCodes.Status400BadRequest,
    };
}
