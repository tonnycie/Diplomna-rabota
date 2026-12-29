using Pero.Application.Common.Models;

namespace Pero.Application.Media;

public interface IMediaService
{
    Task<PagedResult<MediaListItem>> SearchAsync(
        MediaQuery query,
        CancellationToken cancellationToken = default);

    Task<Result<MediaDetail>> GetAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Месеците с файлове, най-новият пръв (Р226): за филтъра по дата.</summary>
    Task<IReadOnlyList<MediaMonth>> MonthsAsync(CancellationToken cancellationToken = default);

    Task<Result<MediaUploadResult>> UploadAsync(
        MediaUpload upload,
        CancellationToken cancellationToken = default);

    Task<Result<MediaDetail>> UpdateAsync(
        Guid id,
        MediaUpdateRequest request,
        CancellationToken cancellationToken = default);

    Task<Result<bool>> DeleteAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Отваря оригинала или дадена версия за отдаване. Пътят идва от базата,
    /// не от адреса — така в URL-а няма нищо, което да се обхожда.
    /// </summary>
    Task<Result<MediaFile>> OpenAsync(
        Guid id,
        string? variant,
        CancellationToken cancellationToken = default);
}
