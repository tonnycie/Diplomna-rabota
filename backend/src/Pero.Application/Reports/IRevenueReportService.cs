using Pero.Application.Common.Models;

namespace Pero.Application.Reports;

/// <summary>„Анализи → Приходи“: колко е продадено, върнато, отстъпено и платено.</summary>
public interface IRevenueReportService
{
    /// <summary>Периодите, седемте карти, точките (те са и таблицата) и сборът.</summary>
    Task<Result<RevenueReportSummary>> SummaryAsync(
        RevenueReportQuery query,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Всички редове по избрания вид ред и сборът — за общото изтегляне
    /// (`IReportExportService`), без сравнението. Непозволен вид ред е отказ
    /// `report.unknown_group` (Р277).
    /// </summary>
    Task<Result<RevenueReportAll>> AllAsync(
        RevenueReportQuery query,
        CancellationToken cancellationToken = default);
}
