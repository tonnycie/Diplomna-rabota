using Pero.Application.Common.Models;

namespace Pero.Application.Reports;

/// <summary>„Анализи → Категории“: продажбите във всяка категория и родителите ѝ.</summary>
public interface ICategoryReportService
{
    /// <summary>Периодите, картите, точките и линиите при „Сравнение“.</summary>
    Task<Result<CategoryReportSummary>> SummaryAsync(
        CategoryReportQuery query,
        CancellationToken cancellationToken = default);

    /// <summary>Редовете на таблицата, страница по страница, и сборът за целия филтър.</summary>
    Task<Result<CategoryReportPage>> ListAsync(
        CategoryReportQuery query,
        CancellationToken cancellationToken = default);

    /// <summary>Всички редове за филтъра, подредени, и сборът — за изтеглянето.</summary>
    Task<Result<CategoryReportAll>> AllAsync(
        CategoryReportQuery query,
        CancellationToken cancellationToken = default);
}
