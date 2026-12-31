using Pero.Application.Common.Models;

namespace Pero.Application.Reports;

/// <summary>„Анализи → Продукти“: кой продукт колко се продава и по-добре ли е от преди.</summary>
public interface IProductReportService
{
    /// <summary>Периодите, трите карти и точките на графиката.</summary>
    Task<Result<ProductReportSummary>> SummaryAsync(
        ProductReportQuery query,
        CancellationToken cancellationToken = default);

    /// <summary>Редовете на таблицата, страница по страница, и сборът за целия филтър.</summary>
    Task<Result<ProductReportPage>> ListAsync(
        ProductReportQuery query,
        CancellationToken cancellationToken = default);

    /// <summary>Файл за български Excel с всички редове и ред „Общо“.</summary>
    Task<Result<ProductReportFile>> CsvAsync(
        ProductReportQuery query,
        CancellationToken cancellationToken = default);
}
