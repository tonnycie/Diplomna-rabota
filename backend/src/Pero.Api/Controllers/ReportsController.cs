using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pero.Application.Common.Models;
using Pero.Application.Reports;
using Pero.Domain.Common;

namespace Pero.Api.Controllers;

/// <summary>
/// „Анализи“ (задача „Анализи“, Етап 2). Политика `Orders`: администратор и
/// управител (Р164) — числата са търговски, редакторът не ги вижда.
///
/// Без логика: периодът, сравнението и отказите са в услугата, за да носят
/// своите кодове `report.…` до екрана.
/// </summary>
[Route("api/reports")]
[Authorize(Policy = Policies.Orders)]
public class ReportsController : ApiControllerBase
{
    private readonly IProductReportService _produkti;

    public ReportsController(IProductReportService produkti)
    {
        _produkti = produkti;
    }

    /// <summary>Периодите, трите карти и точките на графиката.</summary>
    [HttpGet("products/summary")]
    public async Task<IActionResult> ProductsSummary(
        [FromQuery] ProductReportQuery query,
        CancellationToken cancellationToken) =>
        Otgovor(await _produkti.SummaryAsync(query, cancellationToken));

    /// <summary>Редовете на таблицата и сборът за целия филтър.</summary>
    [HttpGet("products")]
    public async Task<IActionResult> Products(
        [FromQuery] ProductReportQuery query,
        CancellationToken cancellationToken) =>
        Otgovor(await _produkti.ListAsync(query, cancellationToken));

    /// <summary>Файл за Excel с всички редове.</summary>
    [HttpGet("products/csv")]
    public async Task<IActionResult> ProductsCsv(
        [FromQuery] ProductReportQuery query,
        CancellationToken cancellationToken)
    {
        var rezultat = await _produkti.CsvAsync(query, cancellationToken);

        if (!rezultat.Succeeded)
        {
            return Fail(StatusCodes.Status400BadRequest, rezultat.Code, rezultat.Error);
        }

        var fayl = rezultat.Value!;

        return File(fayl.Content, fayl.ContentType, fayl.FileName);
    }

    private IActionResult Otgovor<T>(Result<T> rezultat) =>
        rezultat.Succeeded
            ? Ok(rezultat.Value)
            : Fail(StatusCodes.Status400BadRequest, rezultat.Code, rezultat.Error);
}
