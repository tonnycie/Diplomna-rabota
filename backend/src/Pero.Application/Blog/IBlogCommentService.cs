using Pero.Application.Common.Models;

namespace Pero.Application.Blog;

/// <summary>Коментарите: магазинът и панелът (задача „Блог“, Етап 6).</summary>
public interface IBlogCommentService
{
    /// <summary>Одобрените под статията, по 20 горни; статията е видимата в магазина.</summary>
    Task<Result<PagedResult<BlogCommentView>>> ListAsync(
        string slug,
        int page,
        CancellationToken cancellationToken = default);

    /// <summary>Нов коментар от влезлия човек; чака преглед.</summary>
    Task<Result<BlogCommentCreated>> CreateAsync(
        string slug,
        BlogCommentCreateRequest request,
        CancellationToken cancellationToken = default);

    Task<PagedResult<BlogCommentRow>> SearchAsync(BlogCommentQuery query, CancellationToken cancellationToken = default);

    Task<BlogCommentCounts> CountsAsync(Guid? postId, CancellationToken cancellationToken = default);

    Task<Result<BlogBulkResult>> SetStatusAsync(BlogCommentStatusRequest request, CancellationToken cancellationToken = default);

    /// <summary>Отговор от магазина: одобрен веднага; чакащият горен се одобрява с него.</summary>
    Task<Result<BlogCommentRow>> ReplyAsync(Guid id, BlogCommentReplyRequest request, CancellationToken cancellationToken = default);

    /// <summary>Само от „Спам“ и „Кошче“; горният — заедно с отговорите си.</summary>
    Task<BlogBulkResult> DeleteAsync(BlogIdsRequest request, CancellationToken cancellationToken = default);
}
