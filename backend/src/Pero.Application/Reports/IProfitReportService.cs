using Pero.Application.Common.Models;

namespace Pero.Application.Reports;

/// <summary>„Анализи → Печалба“ (Р325–Р330).</summary>
public interface IProfitReportService
{
    Task<Result<ProfitReportSummary>> SummaryAsync(ProfitReportQuery query, CancellationToken cancellationToken = default);

    Task<Result<ProfitReportAll>> AllAsync(ProfitReportQuery query, CancellationToken cancellationToken = default);

    Task<ProfitFillResult> FillMissingAsync(CancellationToken cancellationToken = default);
}
