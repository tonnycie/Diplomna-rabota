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
    private readonly IOrderReportService _porachki;
    private readonly IVariationReportService _variacii;
    private readonly ICategoryReportService _kategorii;
    private readonly ICouponReportService _kodove;
    private readonly IProfitReportService _pechalba;

    public ReportsController(
        IProductReportService produkti,
        IRevenueReportService prihodi,
        IReportExportService izteglyane,
        IOrderReportService porachki,
        IVariationReportService variacii,
        ICategoryReportService kategorii,
        ICouponReportService kodove,
        IProfitReportService pechalba)
    {
        _produkti = produkti;
        _prihodi = prihodi;
        _izteglyane = izteglyane;
        _porachki = porachki;
        _variacii = variacii;
        _kategorii = kategorii;
        _kodove = kodove;
        _pechalba = pechalba;
    }

    /// <summary>„Печалба“: картите, графиката, таблицата, сметката и липсващите данни (Р325).</summary>
    [HttpGet("profit")]
    public async Task<IActionResult> Profit(
        [FromQuery] ProfitReportQuery query,
        CancellationToken cancellationToken) =>
        Otgovor(await _pechalba.SummaryAsync(query, cancellationToken));

    /// <summary>Файлът на „Печалба“ — без данъка (той е за целия период, Р328); ред в дневника.</summary>
    [HttpPost("profit/export")]
    public async Task<IActionResult> ProfitExport(
        ProfitExportRequest request,
        CancellationToken cancellationToken) =>
        Fayl(await _izteglyane.ProfitAsync(request, cancellationToken));

    /// <summary>„Попълни липсващите“ — днешните цени в празните полета на старите поръчки.</summary>
    [HttpPost("profit/fill-missing")]
    public async Task<IActionResult> ProfitFillMissing(CancellationToken cancellationToken) =>
        Ok(await _pechalba.FillMissingAsync(cancellationToken));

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

    /// <summary>„Поръчки“: периодите, четирите карти и точките на графиката.</summary>
    [HttpGet("orders/summary")]
    public async Task<IActionResult> OrdersSummary(
        [FromQuery] OrderReportQuery query,
        CancellationToken cancellationToken) =>
        Otgovor(await _porachki.SummaryAsync(query, cancellationToken));

    /// <summary>„Поръчки“: редовете на таблицата и сборът за целия филтър.</summary>
    [HttpGet("orders")]
    public async Task<IActionResult> Orders(
        [FromQuery] OrderReportQuery query,
        CancellationToken cancellationToken) =>
        Otgovor(await _porachki.ListAsync(query, cancellationToken));

    /// <summary>„Вариации“: картите, точките и линиите при „Сравнение“.</summary>
    [HttpGet("variations/summary")]
    public async Task<IActionResult> VariationsSummary(
        [FromQuery] VariationReportQuery query,
        CancellationToken cancellationToken) =>
        Otgovor(await _variacii.SummaryAsync(query, cancellationToken));

    /// <summary>„Вариации“: редовете на таблицата и сборът.</summary>
    [HttpGet("variations")]
    public async Task<IActionResult> Variations(
        [FromQuery] VariationReportQuery query,
        CancellationToken cancellationToken) =>
        Otgovor(await _variacii.ListAsync(query, cancellationToken));

    /// <summary>„Категории“: картите, точките и линиите при „Сравнение“.</summary>
    [HttpGet("categories/summary")]
    public async Task<IActionResult> CategoriesSummary(
        [FromQuery] CategoryReportQuery query,
        CancellationToken cancellationToken) =>
        Otgovor(await _kategorii.SummaryAsync(query, cancellationToken));

    /// <summary>„Категории“: редовете на таблицата и сборът.</summary>
    [HttpGet("categories")]
    public async Task<IActionResult> Categories(
        [FromQuery] CategoryReportQuery query,
        CancellationToken cancellationToken) =>
        Otgovor(await _kategorii.ListAsync(query, cancellationToken));

    /// <summary>„Кодове за отстъпка“: картите, точките и линиите при „Сравнение“.</summary>
    [HttpGet("coupons/summary")]
    public async Task<IActionResult> CouponsSummary(
        [FromQuery] CouponReportQuery query,
        CancellationToken cancellationToken) =>
        Otgovor(await _kodove.SummaryAsync(query, cancellationToken));

    /// <summary>„Кодове за отстъпка“: редовете на таблицата и сборът.</summary>
    [HttpGet("coupons")]
    public async Task<IActionResult> Coupons(
        [FromQuery] CouponReportQuery query,
        CancellationToken cancellationToken) =>
        Otgovor(await _kodove.ListAsync(query, cancellationToken));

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

    /// <summary>Файлът на „Поръчки“ — Excel, CSV или PDF, всички редове; ред в дневника.</summary>
    [HttpPost("orders/export")]
    public async Task<IActionResult> OrdersExport(
        OrderReportExportRequest request,
        CancellationToken cancellationToken) =>
        Fayl(await _izteglyane.OrdersAsync(request, cancellationToken));

    /// <summary>Файлът на „Вариации“.</summary>
    [HttpPost("variations/export")]
    public async Task<IActionResult> VariationsExport(
        VariationReportExportRequest request,
        CancellationToken cancellationToken) =>
        Fayl(await _izteglyane.VariationsAsync(request, cancellationToken));

    /// <summary>Файлът на „Категории“.</summary>
    [HttpPost("categories/export")]
    public async Task<IActionResult> CategoriesExport(
        CategoryReportExportRequest request,
        CancellationToken cancellationToken) =>
        Fayl(await _izteglyane.CategoriesAsync(request, cancellationToken));

    /// <summary>Файлът на „Кодове за отстъпка“.</summary>
    [HttpPost("coupons/export")]
    public async Task<IActionResult> CouponsExport(
        CouponReportExportRequest request,
        CancellationToken cancellationToken) =>
        Fayl(await _izteglyane.CouponsAsync(request, cancellationToken));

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
