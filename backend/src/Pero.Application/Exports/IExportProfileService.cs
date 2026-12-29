using Pero.Application.Common.Models;

namespace Pero.Application.Exports;

/// <summary>Запазените профили на експорта: CRUD за прозореца „Експортиране“.</summary>
public interface IExportProfileService
{
    /// <summary>Всички профили, по име. Без страници: профилите са шепа.</summary>
    Task<IReadOnlyList<ExportProfileDto>> ListAsync(CancellationToken cancellationToken = default);

    Task<Result<ExportProfileDto>> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<Result<ExportProfileDto>> CreateAsync(
        ExportProfileSaveRequest request,
        CancellationToken cancellationToken = default);

    Task<Result<ExportProfileDto>> UpdateAsync(
        Guid id,
        ExportProfileSaveRequest request,
        CancellationToken cancellationToken = default);

    Task<Result<bool>> DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}
