using Pero.Application.Common.Models;

namespace Pero.Application.Reports;

/// <summary>„Анализи → Приходи“: колко е продадено, върнато, отстъпено и платено.</summary>
public interface IRevenueReportService
{
    /// <summary>Периодите, седемте карти, точките (те са и таблицата) и сборът.</summary>
    Task<Result<RevenueReportSummary>> SummaryAsync(
        RevenueReportQuery query,
        CancellationToken cancellationToken = default);
}
