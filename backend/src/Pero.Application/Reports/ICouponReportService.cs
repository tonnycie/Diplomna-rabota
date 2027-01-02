using Pero.Application.Common.Models;

namespace Pero.Application.Reports;

/// <summary>„Анализи → Кодове за отстъпка“: колко поръчки и колко намаление по код.</summary>
public interface ICouponReportService
{
    /// <summary>Периодите, картите, точките и линиите при „Сравнение“.</summary>
    Task<Result<CouponReportSummary>> SummaryAsync(
        CouponReportQuery query,
        CancellationToken cancellationToken = default);

    /// <summary>Редовете на таблицата, страница по страница, и сборът за целия филтър.</summary>
    Task<Result<CouponReportPage>> ListAsync(
        CouponReportQuery query,
        CancellationToken cancellationToken = default);

    /// <summary>Всички редове за филтъра, подредени, и сборът — за изтеглянето.</summary>
    Task<Result<CouponReportAll>> AllAsync(
        CouponReportQuery query,
        CancellationToken cancellationToken = default);
}
