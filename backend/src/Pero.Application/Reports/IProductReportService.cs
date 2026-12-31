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

    /// <summary>
    /// Всички редове за филтъра, подредени, и сборът — за общото изтегляне
    /// (`IReportExportService`), без страници.
    /// </summary>
    Task<Result<ProductReportAll>> AllAsync(
        ProductReportQuery query,
        CancellationToken cancellationToken = default);
}
