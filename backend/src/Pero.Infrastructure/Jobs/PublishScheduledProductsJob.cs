using Microsoft.Extensions.Logging;
using Pero.Application.Catalog;

namespace Pero.Infrastructure.Jobs;

/// <summary>
/// Публикува узрелите насрочени продукти (Р225): всяка минута, защото
/// „Насрочено за 18:00“ значи 18:00, а не „някъде довечера“.
///
/// Логиката е в <see cref="IProductService.PublishDueScheduledAsync"/>, не
/// тук: интеграционните тестове я викат направо, без Hangfire (флагът
/// `Hangfire:Enabled` го изключва при тях). Задачата е само закачалката към
/// разписанието — като <see cref="LowStockNoticeJob"/>.
///
/// Проверката за пълнота е минала още при насрочването; станалият непълен
/// междувременно се връща в чернова и причината отива в лога, защото в този
/// час няма екран, на който да се покаже.
/// </summary>
public class PublishScheduledProductsJob
{
    private readonly IProductService _produkti;
    private readonly ILogger<PublishScheduledProductsJob> _logger;

    public PublishScheduledProductsJob(
        IProductService produkti,
        ILogger<PublishScheduledProductsJob> logger)
    {
        _produkti = produkti;
        _logger = logger;
    }

    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        var publikuvani = await _produkti.PublishDueScheduledAsync(cancellationToken);

        if (publikuvani > 0)
        {
            _logger.LogInformation("Насрочени и публикувани: {Broy}.", publikuvani);
        }
    }
}
