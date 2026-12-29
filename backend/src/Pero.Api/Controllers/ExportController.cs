using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pero.Application.Common.Models;
using Pero.Application.Exports;
using Pero.Domain.Common;
using Pero.Domain.Exports;

namespace Pero.Api.Controllers;

/// <summary>
/// Експортът на продукти и профилите му (задача „Експорт/импорт“, Етап 1).
///
/// Всичко е под политиката „каталог“ — като писането на продукти: експортът
/// изнася целия каталог с цени и наличности, а профилите са настройки на
/// същото. Редактор без право на запис няма работа тук.
/// </summary>
[Authorize(Policy = Policies.Catalog)]
public class ExportController : ApiControllerBase
{
    private readonly IProductExportService _eksport;
    private readonly IExportProfileService _profili;

    public ExportController(IProductExportService eksport, IExportProfileService profili)
    {
        _eksport = eksport;
        _profili = profili;
    }

    /// <summary>
    /// Генерира файла и го връща за сваляне. POST, не GET: настройките са
    /// цяло тяло, а действието пише ред в одитния дневник.
    /// </summary>
    [HttpPost("api/products/export")]
    public async Task<IActionResult> Generate(
        ExportRequest request,
        CancellationToken cancellationToken)
    {
        var rezultat = await _eksport.GenerateAsync(request, cancellationToken);

        if (!rezultat.Succeeded)
        {
            return Fail(StatusCodes.Status404NotFound, rezultat.Code, rezultat.Error);
        }

        var fayl = rezultat.Value!;

        // Броячите отиват в заглавки: тялото е файлът, а прозорецът иска да
        // каже „изнесени N продукта“ без да го разархивира.
        Response.Headers["X-Export-Rows"] = fayl.Rows.ToString();
        Response.Headers["X-Export-Products"] = fayl.Products.ToString();

        return File(fayl.Bytes, fayl.ContentType, fayl.FileName);
    }

    /// <summary>
    /// Наличните колони за шаблон — за отмятане и преименуване в прозореца.
    /// </summary>
    [HttpGet("api/products/export/columns")]
    public IActionResult Columns([FromQuery] string? template)
    {
        if (!Enum.TryParse<ExportTemplate>(
                string.IsNullOrEmpty(template) ? nameof(ExportTemplate.Nash) : template,
                ignoreCase: true,
                out var shablon))
        {
            return Fail(
                StatusCodes.Status400BadRequest,
                "export.unknown_template",
                "Непознат шаблон. Възможните са: "
                + string.Join(", ", Enum.GetNames<ExportTemplate>()));
        }

        return Ok(_eksport.Columns(shablon));
    }

    // --- Профилите -----------------------------------------------------------

    [HttpGet("api/export-profiles")]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        Ok(await _profili.ListAsync(cancellationToken));

    [HttpGet("api/export-profiles/{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken) =>
        Otgovor(await _profili.GetAsync(id, cancellationToken));

    [HttpPost("api/export-profiles")]
    public async Task<IActionResult> Create(
        ExportProfileSaveRequest request,
        CancellationToken cancellationToken)
    {
        var rezultat = await _profili.CreateAsync(request, cancellationToken);

        return rezultat.Succeeded
            ? CreatedAtAction(nameof(Get), new { id = rezultat.Value!.Id }, rezultat.Value)
            : Fail(StatusCodes.Status400BadRequest, rezultat.Code, rezultat.Error);
    }

    [HttpPut("api/export-profiles/{id:guid}")]
    public async Task<IActionResult> Update(
        Guid id,
        ExportProfileSaveRequest request,
        CancellationToken cancellationToken) =>
        Otgovor(await _profili.UpdateAsync(id, request, cancellationToken));

    [HttpDelete("api/export-profiles/{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken) =>
        Otgovor(await _profili.DeleteAsync(id, cancellationToken));

    private IActionResult Otgovor<T>(Result<T> rezultat) => rezultat.Succeeded
        ? Ok(rezultat.Value)
        : Fail(StatusCodes.Status404NotFound, rezultat.Code, rezultat.Error);
}
