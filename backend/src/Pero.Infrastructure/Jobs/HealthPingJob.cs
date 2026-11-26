using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Pero.Application.Common.Interfaces;

namespace Pero.Infrastructure.Jobs;

/// <summary>
/// Задача за проверка, че работникът на Hangfire наистина върви и има връзка с
/// базата. В следващите етапи я заменят истинските задачи — изпращане на
/// имейли от EmailOutbox, генериране на фийдове, изтичане на точки.
/// </summary>
public class HealthPingJob
{
    private readonly IPeroDbContext _context;
    private readonly ILogger<HealthPingJob> _logger;

    public HealthPingJob(IPeroDbContext context, ILogger<HealthPingJob> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        var broi = await _context.SiteSettings.CountAsync(cancellationToken);

        _logger.LogInformation(
            "Фонова проверка: базата отговаря, {Broi} настройки на сайта.",
            broi);
    }
}