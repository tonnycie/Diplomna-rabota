using Pero.Application.Common.Models;

namespace Pero.Application.Reports;

/// <summary>„Анализи → Поръчки“: колко поръчки, от какви клиенти, за колко и с какъв код.</summary>
public interface IOrderReportService
{
    /// <summary>Периодите, четирите карти и точките на графиката.</summary>
    Task<Result<OrderReportSummary>> SummaryAsync(
        OrderReportQuery query,
        CancellationToken cancellationToken = default);

    /// <summary>Редовете на таблицата, страница по страница, и сборът за целия филтър.</summary>
    Task<Result<OrderReportPage>> ListAsync(
        OrderReportQuery query,
        CancellationToken cancellationToken = default);

    /// <summary>Всички редове за филтъра, подредени, и сборът — за изтеглянето.</summary>
    Task<Result<OrderReportAll>> AllAsync(
        OrderReportQuery query,
        CancellationToken cancellationToken = default);
}
