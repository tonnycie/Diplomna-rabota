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
    private readonly IRevenueReportService _prihodi;
    private readonly IReportExportService _izteglyane;

    public ReportsController(
        IProductReportService produkti,
        IRevenueReportService prihodi,
        IReportExportService izteglyane)
    {
        _produkti = produkti;
        _prihodi = prihodi;
        _izteglyane = izteglyane;
    }

    /// <summary>„Приходи“: картите, графиката и таблицата от една заявка.</summary>
    [HttpGet("revenue")]
    public async Task<IActionResult> Revenue(
        [FromQuery] RevenueReportQuery query,
        CancellationToken cancellationToken) =>
        Otgovor(await _prihodi.SummaryAsync(query, cancellationToken));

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

    /// <summary>
    /// Файлът на „Приходи“: Excel, CSV или PDF, с избраните колони и всички
    /// редове. POST, защото оставя ред в дневника.
    /// </summary>
    [HttpPost("revenue/export")]
    public async Task<IActionResult> RevenueExport(
        RevenueExportRequest request,
        CancellationToken cancellationToken) =>
        Fayl(await _izteglyane.RevenueAsync(request, cancellationToken));

    /// <summary>Файлът на „Продукти“ — заменя стария `GET products/csv`.</summary>
    [HttpPost("products/export")]
    public async Task<IActionResult> ProductsExport(
        ProductReportExportRequest request,
        CancellationToken cancellationToken) =>
        Fayl(await _izteglyane.ProductsAsync(request, cancellationToken));

    private IActionResult Fayl(Result<ReportFile> rezultat)
    {
        if (!rezultat.Succeeded)
        {
            return Fail(StatusCodes.Status400BadRequest, rezultat.Code, rezultat.Error);
        }

        var fayl = rezultat.Value!;

        // Броят редове отива в заглавка: тялото е файлът, а панелът може да го
        // каже без да го отваря (както при експорта на продукти).
        Response.Headers["X-Export-Rows"] = fayl.Rows.ToString(System.Globalization.CultureInfo.InvariantCulture);

        return File(fayl.Content, fayl.ContentType, fayl.FileName);
    }

    private IActionResult Otgovor<T>(Result<T> rezultat) =>
        rezultat.Succeeded
            ? Ok(rezultat.Value)
            : Fail(StatusCodes.Status400BadRequest, rezultat.Code, rezultat.Error);
}
