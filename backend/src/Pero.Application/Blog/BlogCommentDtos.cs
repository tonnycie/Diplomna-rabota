namespace Pero.Application.Blog;

/*
 * Коментарите (задача „Блог“, Етап 6). Никъде тук няма имейл, потребителско
 * име или ид на човек (решение 14): авторът е само името над коментара.
 */

/// <summary>Отговор под коментар в магазина — на едно ниво (решение 12).</summary>
public record BlogCommentReplyView(Guid Id, string AuthorName, bool IsShop, string Body, DateTimeOffset CreatedAt);

/// <summary>
/// Коментар в магазина: само одобрените, отговорите — одобрените, от най-стария.
/// `IsShop` носи знака на магазина: по него, не по името, за да не може клиент
/// с име „Перо“ да мине за магазина.
/// </summary>
public record BlogCommentView(
    Guid Id,
    string AuthorName,
    bool IsShop,
    string Body,
    DateTimeOffset CreatedAt,
    IReadOnlyList<BlogCommentReplyView> Replies);

/// <summary>`POST /api/blog/articles/{slug}/comments`.</summary>
public record BlogCommentCreateRequest(string? Body, Guid? ParentId, string? Name);

/// <summary>Всеки нов коментар чака преглед — и на служител.</summary>
public record BlogCommentCreated(string Status);

/// <summary>`GET /api/blog/comments` в панела.</summary>
public class BlogCommentQuery
{
    /// <summary>Празно — „Всички“: чакащите и одобрените.</summary>
    public string? Status { get; set; }

    public Guid? PostId { get; set; }

    /// <summary>В текста и в името.</summary>
    public string? Search { get; set; }

    public int Page { get; set; } = 1;

    public int PageSize { get; set; } = 20;
}

/// <summary>
/// Ред в „Коментари“. `ReplyTo` е името на горния коментар, когато редът е
/// отговор. `RepliesCount` е за въпроса при изтриване завинаги.
/// </summary>
public record BlogCommentRow(
    Guid Id,
    string AuthorName,
    bool IsShop,
    string Body,
    string Status,
    DateTimeOffset CreatedAt,
    Guid PostId,
    string PostTitle,
    Guid? ParentId,
    string? ReplyTo,
    int RepliesCount);

/// <summary>„Всички“ са чакащите и одобрените — като „Всички“ при публикациите без кошчето.</summary>
public record BlogCommentCounts(int All, int Pending, int Approved, int Spam, int Trashed);

public record BlogCommentStatusRequest(IReadOnlyList<Guid> Ids, string Status);

public record BlogCommentReplyRequest(string? Body);
