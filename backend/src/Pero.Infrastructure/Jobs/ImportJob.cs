using Pero.Application.Imports;

namespace Pero.Infrastructure.Jobs;

/// <summary>
/// Фоновата задача на импорта — закачалката към Hangfire, както
/// <see cref="PublishScheduledProductsJob"/>. Логиката е в
/// <see cref="ImportRunner"/> и тестовете я викат направо, без Hangfire.
/// </summary>
public class ImportJob
{
    private readonly ImportRunner _izpalnitel;

    public ImportJob(ImportRunner izpalnitel)
    {
        _izpalnitel = izpalnitel;
    }

    public Task RunAsync(Guid runId, CancellationToken cancellationToken = default) =>
        _izpalnitel.RunAsync(runId, cancellationToken);
}

/// <summary>Опашката в производство: fire-and-forget през Hangfire.</summary>
public class HangfireImportQueue : IImportQueue
{
    public void Pusni(Guid runId) =>
        Hangfire.BackgroundJob.Enqueue<ImportJob>(job => job.RunAsync(runId, CancellationToken.None));
}

/// <summary>
/// Опашката при изключен Hangfire (интеграционните тестове): никой не тръгва
/// сам — тестът вика <see cref="ImportRunner"/> направо, както вика и
/// публикуването на насрочените.
/// </summary>
public class NullImportQueue : IImportQueue
{
    public void Pusni(Guid runId)
    {
        // Нарочно празно.
    }
}
