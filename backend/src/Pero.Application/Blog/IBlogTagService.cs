using Pero.Application.Common.Models;

namespace Pero.Application.Blog;

/// <summary>Етикетите на блога в панела (2.2).</summary>
public interface IBlogTagService
{
    Task<PagedResult<BlogTagRow>> ListAsync(BlogTagQuery query, CancellationToken cancellationToken = default);

    /// <summary>Всички, ид и име: за отметките в лентата на публикацията.</summary>
    Task<IReadOnlyList<BlogTermOption>> OptionsAsync(CancellationToken cancellationToken = default);

    Task<Result<BlogTagRow>> CreateAsync(BlogTagRequest request, CancellationToken cancellationToken = default);

    Task<Result<BlogTagRow>> UpdateAsync(Guid id, BlogTagRequest request, CancellationToken cancellationToken = default);

    /// <summary>Винаги минава: разкача се от публикациите, те остават.</summary>
    Task<BlogBulkResult> DeleteAsync(BlogIdsRequest request, CancellationToken cancellationToken = default);
}
