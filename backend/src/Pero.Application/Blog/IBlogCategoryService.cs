using Pero.Application.Common.Models;

namespace Pero.Application.Blog;

/// <summary>Категориите на блога в панела (2.2).</summary>
public interface IBlogCategoryService
{
    /// <summary>Всички наведнъж, в реда на дървото; търсенето е по име.</summary>
    Task<IReadOnlyList<BlogCategoryRow>> ListAsync(string? search, CancellationToken cancellationToken = default);

    Task<Result<BlogCategoryRow>> CreateAsync(BlogCategoryRequest request, CancellationToken cancellationToken = default);

    Task<Result<BlogCategoryRow>> UpdateAsync(Guid id, BlogCategoryRequest request, CancellationToken cancellationToken = default);

    /// <summary>Винаги минава (решение 11): разкача и качва подкатегориите едно ниво.</summary>
    Task<BlogBulkResult> DeleteAsync(BlogIdsRequest request, CancellationToken cancellationToken = default);
}
