using Pero.Application.Common.Models;

namespace Pero.Application.Reports;

/// <summary>„Анализи → Вариации“: кои вариации (членове на групи) колко се продават.</summary>
public interface IVariationReportService
{
    /// <summary>Периодите, картите, точките и линиите при „Сравнение“.</summary>
    Task<Result<VariationReportSummary>> SummaryAsync(
        VariationReportQuery query,
        CancellationToken cancellationToken = default);

    /// <summary>Редовете на таблицата, страница по страница, и сборът за целия филтър.</summary>
    Task<Result<VariationReportPage>> ListAsync(
        VariationReportQuery query,
        CancellationToken cancellationToken = default);

    /// <summary>Всички редове за филтъра, подредени, и сборът — за изтеглянето.</summary>
    Task<Result<VariationReportAll>> AllAsync(
        VariationReportQuery query,
        CancellationToken cancellationToken = default);
}
