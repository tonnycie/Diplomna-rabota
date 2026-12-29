using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pero.Application.Common.Models;
using Pero.Application.Imports;
using Pero.Domain.Common;
using Pero.Domain.Imports;
using Pero.Domain.Reports;

namespace Pero.Api.Controllers;

/// <summary>
/// Импортът на продукти (задача „Експорт/импорт“, Етап 2): качване →
/// съпоставяне на колоните → преглед (dry run) → фоново пускане с прогрес.
///
/// Всичко под „каталог“, като писането на продукти: редактор без право на
/// запис не вижда импорт (изискването на Етап 4 за правата).
/// </summary>
[Authorize(Policy = Policies.Catalog)]
public class ImportController : ApiControllerBase
{
    private readonly IProductImportService _import;

    public ImportController(IProductImportService import)
    {
        _import = import;
    }

    /// <summary>
    /// Качването. Таванът е негов, не общият на медията: CSV с цял каталог е
    /// по-голям от една снимка (50 MB, с ясна грешка при надвишаване).
    /// </summary>
    [HttpPost("api/import/upload")]
    [RequestSizeLimit(ImportLimits.MaxFileBytes + 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = ImportLimits.MaxFileBytes + 1024 * 1024)]
    public async Task<IActionResult> Upload(IFormFile? file, CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
        {
            return Fail(
                StatusCodes.Status400BadRequest,
                "import.no_file",
                "Качи CSV файл в полето „file“.");
        }

        await using var potok = file.OpenReadStream();

        var rezultat = await _import.UploadAsync(
            file.FileName, file.Length, potok, cancellationToken);

        return rezultat.Succeeded
            ? Ok(rezultat.Value)
            : Fail(StatusCodes.Status400BadRequest, rezultat.Code, rezultat.Error);
    }

    /// <summary>Прегледът: какво БИ станало. Нищо не се записва.</summary>
    [HttpPost("api/import-runs/{id:guid}/dry-run")]
    public async Task<IActionResult> DryRun(
        Guid id,
        ImportSettingsRequest request,
        CancellationToken cancellationToken) =>
        Otgovor(await _import.DryRunAsync(id, request, cancellationToken));

    /// <summary>Пуска импорта като фонова задача. Отговорът е веднага — панелът пита после.</summary>
    [HttpPost("api/import-runs/{id:guid}/start")]
    public async Task<IActionResult> Start(
        Guid id,
        ImportSettingsRequest request,
        CancellationToken cancellationToken)
    {
        var rezultat = await _import.StartAsync(id, request, cancellationToken);

        if (!rezultat.Succeeded)
        {
            return Fail(KodKamStatus(rezultat.Code), rezultat.Code, rezultat.Error);
        }

        return Accepted($"/api/import-runs/{id}", rezultat.Value);
    }

    [HttpGet("api/import-runs")]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        Ok(await _import.ListAsync(cancellationToken));

    [HttpGet("api/import-runs/{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken) =>
        Otgovor(await _import.GetAsync(id, cancellationToken));

    [HttpGet("api/import-runs/{id:guid}/errors")]
    public async Task<IActionResult> Errors(Guid id, CancellationToken cancellationToken) =>
        Otgovor(await _import.ErrorsAsync(id, cancellationToken));

    /// <summary>Отчетът за грешките като CSV за сваляне (изискване на Етап 4).</summary>
    [HttpGet("api/import-runs/{id:guid}/errors.csv")]
    public async Task<IActionResult> ErrorsCsv(Guid id, CancellationToken cancellationToken)
    {
        var rezultat = await _import.ErrorsAsync(id, cancellationToken);

        if (!rezultat.Succeeded)
        {
            return Fail(StatusCodes.Status404NotFound, rezultat.Code, rezultat.Error);
        }

        var csv = CsvWriter.Sglobi(
            ["Ред", "Вид", "Съобщение", "Начало на реда"],
            rezultat.Value!.Select(IReadOnlyList<string> (red) =>
            [
                red.RowNumber.ToString(),
                red.Warning ? "предупреждение" : "грешка",
                red.Message,
                red.RawRow,
            ]));

        return File(
            System.Text.Encoding.UTF8.GetBytes(csv),
            "text/csv; charset=utf-8",
            $"import-greshki-{id:N}.csv");
    }

    /// <summary>Моли вървящия импорт да спре между два продукта.</summary>
    [HttpPost("api/import-runs/{id:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken cancellationToken)
    {
        var rezultat = await _import.CancelAsync(id, cancellationToken);

        return rezultat.Succeeded
            ? Ok(rezultat.Value)
            : Fail(KodKamStatus(rezultat.Code), rezultat.Code, rezultat.Error);
    }

    private IActionResult Otgovor<T>(Result<T> rezultat) => rezultat.Succeeded
        ? Ok(rezultat.Value)
        : Fail(KodKamStatus(rezultat.Code), rezultat.Code, rezultat.Error);

    private static int KodKamStatus(string? kod) => kod switch
    {
        "import.not_found" => StatusCodes.Status404NotFound,
        "import.already_started" or "import.not_running" => StatusCodes.Status409Conflict,
        _ => StatusCodes.Status400BadRequest,
    };
}
