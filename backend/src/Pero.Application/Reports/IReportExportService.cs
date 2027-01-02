using Pero.Application.Common.Models;

namespace Pero.Application.Reports;

/// <summary>
/// Изтеглянето на справка — общо за всички (задача „Анализи → Приходи“,
/// Етап 4, Р270): Excel, CSV или PDF, избрани колони, всички редове за
/// периода и филтъра, ред „Общо“, ред в дневника (Р271).
///
/// Отделна услуга, за да не получават услугите на справките нови
/// зависимости: тя ги пита за всички редове и сбора.
/// </summary>
public interface IReportExportService
{
    Task<Result<ReportFile>> RevenueAsync(
        RevenueExportRequest request,
        CancellationToken cancellationToken = default);

    Task<Result<ReportFile>> ProductsAsync(
        ProductReportExportRequest request,
        CancellationToken cancellationToken = default);

    Task<Result<ReportFile>> OrdersAsync(
        OrderReportExportRequest request,
        CancellationToken cancellationToken = default);

    Task<Result<ReportFile>> VariationsAsync(
        VariationReportExportRequest request,
        CancellationToken cancellationToken = default);

    Task<Result<ReportFile>> CategoriesAsync(
        CategoryReportExportRequest request,
        CancellationToken cancellationToken = default);

    Task<Result<ReportFile>> CouponsAsync(
        CouponReportExportRequest request,
        CancellationToken cancellationToken = default);

    Task<Result<ReportFile>> ProfitAsync(
        ProfitExportRequest request,
        CancellationToken cancellationToken = default);
}
