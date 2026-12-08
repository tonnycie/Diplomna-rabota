using Pero.Application.Common.Models;

namespace Pero.Application.Catalog;

public interface ISeriesService
{
    /// <summary>
    /// Сериите на една марка, подредени. Без страници: марка с повече от
    /// няколко серии не съществува — Parker има пет.
    /// </summary>
    Task<Result<IReadOnlyList<SeriesListItem>>> ListAsync(
        Guid brandId,
        CancellationToken cancellationToken = default);

    Task<Result<SeriesDetail>> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<Result<SeriesDetail>> CreateAsync(
        Guid brandId,
        SeriesCreateRequest request,
        CancellationToken cancellationToken = default);

    Task<Result<SeriesDetail>> UpdateAsync(
        Guid id,
        SeriesUpdateRequest request,
        CancellationToken cancellationToken = default);

    Task<Result<bool>> DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}
