using Microsoft.Extensions.Logging;
using Pero.Application.Feeds;

namespace Pero.Infrastructure.Jobs;

/// <summary>
/// Генерира узрелите по интервала си фидове — всяка минута, по модела на
/// насроченото публикуване: задачата е само закачалката, логиката е в
/// <see cref="IFeedService.GenerateDueAsync"/> и тестовете я викат направо.
/// Пак там върви и чистката на лога на тегленията (90 дни).
/// </summary>
public class GenerateFeedsJob
{
    private readonly IFeedService _fidove;
    private readonly ILogger<GenerateFeedsJob> _logger;

    public GenerateFeedsJob(IFeedService fidove, ILogger<GenerateFeedsJob> logger)
    {
        _fidove = fidove;
        _logger = logger;
    }

    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        var generirani = await _fidove.GenerateDueAsync(cancellationToken);

        if (generirani > 0)
        {
            _logger.LogInformation("Генерирани фидове: {Broy}.", generirani);
        }
    }
}
