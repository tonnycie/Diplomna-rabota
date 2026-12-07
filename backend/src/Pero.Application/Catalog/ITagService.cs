using Pero.Application.Common.Models;

namespace Pero.Application.Catalog;

public interface ITagService
{
    Task<PagedResult<TagListItem>> SearchAsync(
        TagQuery query,
        CancellationToken cancellationToken = default);

    Task<Result<TagDetail>> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<Result<TagDetail>> CreateAsync(
        TagCreateRequest request,
        CancellationToken cancellationToken = default);

    Task<Result<TagDetail>> UpdateAsync(
        Guid id,
        TagUpdateRequest request,
        CancellationToken cancellationToken = default);

    Task<Result<bool>> DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}
