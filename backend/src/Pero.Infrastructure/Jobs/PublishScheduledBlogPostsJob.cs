using Microsoft.Extensions.Logging;
using Pero.Application.Blog;

namespace Pero.Infrastructure.Jobs;

/// <summary>
/// Публикува узрелите насрочени статии — всяка минута, по образеца на
/// <see cref="PublishScheduledProductsJob"/>. Логиката е в
/// <see cref="IBlogPostService.PublishDueScheduledAsync"/>: тестовете я викат
/// направо, без Hangfire. Задачата е само закачалката към разписанието.
/// </summary>
public class PublishScheduledBlogPostsJob
{
    private readonly IBlogPostService _publikacii;
    private readonly ILogger<PublishScheduledBlogPostsJob> _logger;

    public PublishScheduledBlogPostsJob(
        IBlogPostService publikacii,
        ILogger<PublishScheduledBlogPostsJob> logger)
    {
        _publikacii = publikacii;
        _logger = logger;
    }

    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        var publikuvani = await _publikacii.PublishDueScheduledAsync(cancellationToken);

        if (publikuvani > 0)
        {
            _logger.LogInformation("Насрочени и публикувани статии: {Broy}.", publikuvani);
        }
    }
}
