namespace Pero.Application.Blog;

/// <summary>Кодовете на статусите в заявките — имената на `BlogPostStatus`.</summary>
public static class BlogPostStatuses
{
    public const string Draft = "Draft";
    public const string Published = "Published";
    public const string Trashed = "Trashed";
    public const string PendingReview = "PendingReview";
    public const string Scheduled = "Scheduled";
    public const string Private = "Private";

    public static readonly string[] All = [Draft, Published, Trashed, PendingReview, Scheduled, Private];
}

/// <summary>`GET /api/blog/posts` (2.1). Без статус: всички без кошчето.</summary>
public class BlogPostQuery
{
    public string? Status { get; set; }

    public string? Search { get; set; }

    public int Page { get; set; } = 1;

    public int PageSize { get; set; } = 20;
}

/// <summary>Ред от „Всички“. Имената, не ид-тата: таблицата ги показва.</summary>
public record BlogPostRow(
    Guid Id,
    string Title,
    string Slug,
    string Status,
    string AuthorName,
    IReadOnlyList<string> Categories,
    IReadOnlyList<string> Tags,
    int ApprovedComments,
    int PendingComments,

    // Всички, и в спама и кошчето: толкова падат при изтриване завинаги — въпросът
    // в панела казва точно това число (4.1).
    int TotalComments,
    DateTimeOffset? PublishedAt,
    DateTimeOffset? ScheduledFor,
    DateTimeOffset UpdatedAt);

/// <summary>Броячите над таблицата. „Всички“ е без кошчето — личните са в него.</summary>
public record BlogPostCounts(
    int All,
    int Published,
    int Drafts,
    int PendingReview,
    int Scheduled,
    int Trashed,
    int Private);

/// <summary>Картинката: ид и алтернативният текст от библиотеката.</summary>
public record BlogImageRef(Guid Id, string? Alt);

public record BlogPostDetail(
    Guid Id,
    string Title,
    string Slug,
    string ContentHtml,
    string Status,
    Guid AuthorId,
    string AuthorName,
    BlogImageRef? FeaturedImage,
    IReadOnlyList<Guid> CategoryIds,
    IReadOnlyList<Guid> TagIds,
    bool CommentsEnabled,
    DateTimeOffset? PublishedAt,
    DateTimeOffset? ScheduledFor,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt,

    // Часът на сървъра: панелът мери по него насрочването (Р202).
    DateTimeOffset ServerNow,

    // „Standard“ или „Wide“ (довършване, Етап 3).
    string Template);

public record BlogPostCreateRequest(
    string Title,
    string? Slug,
    string? ContentHtml,
    IReadOnlyList<Guid>? CategoryIds,
    IReadOnlyList<Guid>? TagIds,
    Guid? FeaturedImageMediaAssetId,
    Guid? AuthorId,
    bool CommentsEnabled = true,
    bool Publish = false,

    // Липсващ е „Standard“ (Етап 3); непознат — 400 по поле „template“.
    string? Template = null);

public record BlogPostUpdateRequest(
    string Title,
    string? Slug,
    string? ContentHtml,
    IReadOnlyList<Guid>? CategoryIds,
    IReadOnlyList<Guid>? TagIds,
    Guid? FeaturedImageMediaAssetId,
    Guid? AuthorId,
    bool CommentsEnabled = true,

    // Липсващ не сменя шаблона (Етап 3); непознат — 400 по поле „template“.
    string? Template = null);

/// <summary>Смяната на статус от лентата: четирите цели на менюто.</summary>
public record BlogPostStatusRequest(string Status, DateTimeOffset? ScheduledFor);

/// <summary>Масовите действия (Р174): една заявка с целия избор.</summary>
public record BlogIdsRequest(IReadOnlyList<Guid> Ids);

/// <summary>Отчетът „Успели: N. Пропуснати: …“, както в „Категории“.</summary>
public record BlogBulkResult(int Succeeded, IReadOnlyList<BlogBulkSkipped> Skipped);

public record BlogBulkSkipped(Guid Id, string Name, string Reason);

/// <summary>Автор за падащото меню — без имейл (решение 14).</summary>
public record BlogAuthorOption(Guid Id, string Name);

/// <summary>Картичката на блока „Продукт“ в редактора.</summary>
public record BlogProductCardDto(
    Guid Id,
    string Name,
    Guid? ImageMediaAssetId,
    decimal? Price,
    bool Visible);
