namespace Pero.Application.Feeds;

/// <summary>Филтрите на фида: кои продукти влизат (решение 11).</summary>
/// <param name="CategoryIds">Категории, с подкатегориите им. Null = всички.</param>
/// <param name="Kinds">Типове продукти. Null = всички.</param>
/// <param name="IncludeOutOfStock">
/// Изчерпаните влизат като out_of_stock ПО ПОДРАЗБИРАНЕ (Google и Meta така
/// съветват); false ги маха от фида.
/// </param>
public sealed record FeedFilters(
    Guid[]? CategoryIds = null,
    string[]? Kinds = null,
    bool IncludeOutOfStock = true);

/// <summary>Създаване/промяна на фид — все същите полета.</summary>
public sealed record FeedSaveRequest(
    string Kind,
    string Name,
    string Format,
    int IntervalMinutes,
    string[]? Columns,
    FeedFilters? Filters,
    bool IsActive = true);

/// <summary>Фидът, както панелът го чете.</summary>
public sealed record FeedDto(
    Guid Id,
    string Kind,
    string Name,
    string Format,
    string Url,
    int IntervalMinutes,

    // Препоръката на сървъра (решение 3/15) и предупреждението, когато
    // избраното е по-често от разумното за този брой продукти.
    int RecommendedIntervalMinutes,
    string? IntervalWarning,
    string[] Columns,
    FeedFilters Filters,
    bool IsActive,
    DateTimeOffset? LastGeneratedAt,
    int LastProductCount,
    int LastSkippedCount,
    string? LastError,
    DateTimeOffset? LastFetchAt,
    DateTimeOffset CreatedAt);

/// <summary>Резултатът от „Генерирай сега“.</summary>
public sealed record FeedGenerateResult(int Products, int Skipped, long DurationMs);

/// <summary>Последният генериран файл, готов за сервиране от публичната точка.</summary>
public sealed record FeedFile(
    Guid FeedId,
    Stream Content,
    long Bytes,
    string ContentType,
    string ETag,
    DateTimeOffset LastModified);
