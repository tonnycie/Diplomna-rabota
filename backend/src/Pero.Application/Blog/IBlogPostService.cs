using Pero.Application.Common.Models;

namespace Pero.Application.Blog;

/// <summary>Публикациите в панела (2.1), под политика `Content`.</summary>
public interface IBlogPostService
{
    Task<PagedResult<BlogPostRow>> SearchAsync(BlogPostQuery query, CancellationToken cancellationToken = default);

    Task<BlogPostCounts> CountsAsync(CancellationToken cancellationToken = default);

    Task<Result<BlogPostDetail>> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<Result<BlogPostDetail>> CreateAsync(BlogPostCreateRequest request, CancellationToken cancellationToken = default);

    Task<Result<BlogPostDetail>> UpdateAsync(Guid id, BlogPostUpdateRequest request, CancellationToken cancellationToken = default);

    Task<Result<BlogPostDetail>> SetStatusAsync(Guid id, BlogPostStatusRequest request, CancellationToken cancellationToken = default);

    Task<BlogBulkResult> TrashAsync(BlogIdsRequest request, CancellationToken cancellationToken = default);

    Task<BlogBulkResult> RestoreAsync(BlogIdsRequest request, CancellationToken cancellationToken = default);

    /// <summary>Окончателно, само от кошчето: другите редове са пропуснати с причина.</summary>
    Task<BlogBulkResult> DeleteAsync(BlogIdsRequest request, CancellationToken cancellationToken = default);

    /// <summary>Активните потребители с право `Content`, без имейл.</summary>
    Task<IReadOnlyList<BlogAuthorOption>> AuthorsAsync(CancellationToken cancellationToken = default);

    /// <summary>Картичките на блока „Продукт“ в редактора, и за непубликуваните.</summary>
    Task<IReadOnlyList<BlogProductCardDto>> ProductCardsAsync(
        IReadOnlyList<Guid> ids,
        CancellationToken cancellationToken = default);

    /// <summary>Фоновата задача: публикува насрочените, чийто час е дошъл.</summary>
    Task<int> PublishDueScheduledAsync(CancellationToken cancellationToken = default);
}
