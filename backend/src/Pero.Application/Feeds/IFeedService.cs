using Pero.Application.Common.Models;

namespace Pero.Application.Feeds;

/// <summary>Хранилището на генерираните фид файлове — с атомарна подмяна.</summary>
public interface IFeedFileStorage
{
    /// <summary>
    /// Записва във временен файл и го премества на мястото АТОМАРНО: който
    /// тегли в този миг, получава или стария цял файл, или новия цял — никога
    /// половин (изискването на Етап 3).
    /// </summary>
    Task SaveAtomicAsync(string relativePath, byte[] content, CancellationToken cancellationToken = default);

    Stream OpenRead(string relativePath);

    long Size(string relativePath);

    bool Exists(string relativePath);

    void Delete(string relativePath);
}

/// <summary>Динамичните фидове: настройка, генериране, публично сервиране.</summary>
public interface IFeedService
{
    Task<IReadOnlyList<FeedDto>> ListAsync(CancellationToken cancellationToken = default);

    Task<Result<FeedDto>> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<Result<FeedDto>> CreateAsync(
        FeedSaveRequest request,
        CancellationToken cancellationToken = default);

    Task<Result<FeedDto>> UpdateAsync(
        Guid id,
        FeedSaveRequest request,
        CancellationToken cancellationToken = default);

    Task<Result<bool>> DeleteAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Нов таен ключ: старият адрес става 404 веднага.</summary>
    Task<Result<FeedDto>> RotateTokenAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>„Генерирай сега“ — ръчното, с ред в одита.</summary>
    Task<Result<FeedGenerateResult>> GenerateAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Генерира узрелите по интервала си фидове и чисти лога на тегленията
    /// (90 дни) — тялото на фоновата задача; тестовете го викат направо.
    /// </summary>
    Task<int> GenerateDueAsync(CancellationToken cancellationToken = default);

    /// <summary>Файлът за публичната точка, по token. Null значи 404.</summary>
    Task<FeedFile?> PublicFileAsync(string token, CancellationToken cancellationToken = default);

    /// <summary>Ред в лога на тегленията — пише го публичната точка за всеки отговор.</summary>
    Task LogFetchAsync(
        Guid feedId,
        int statusCode,
        long bytes,
        string? userAgent,
        string? ipAddress,
        CancellationToken cancellationToken = default);
}
