using Pero.Application.Common.Models;

namespace Pero.Application.Catalog;

public interface IBrandService
{
    Task<PagedResult<BrandListItem>> SearchAsync(
        BrandQuery query,
        CancellationToken cancellationToken = default);

    Task<Result<BrandDetail>> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<Result<BrandDetail>> CreateAsync(
        BrandCreateRequest request,
        CancellationToken cancellationToken = default);

    Task<Result<BrandDetail>> UpdateAsync(
        Guid id,
        BrandUpdateRequest request,
        CancellationToken cancellationToken = default);

    Task<Result<bool>> DeleteAsync(Guid id, CancellationToken cancellationToken = default);

    Task<BrandBulkResult> BulkAsync(
        BrandBulkRequest request,
        CancellationToken cancellationToken = default);
}
