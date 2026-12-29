using Pero.Application.Common.Models;

namespace Pero.Application.Imports;

/// <summary>
/// Импортът на продукти: качване → съпоставяне → преглед → фоново пускане —
/// протичането от промпта (решения 5–10, 15).
/// </summary>
public interface IProductImportService
{
    /// <summary>
    /// Приема файла, разпознава източника и предлага съпоставяне. Създава
    /// записа на пуска (състояние „качен“); нищо друго не се пише.
    /// </summary>
    Task<Result<ImportUploadResult>> UploadAsync(
        string fileName,
        long length,
        Stream content,
        CancellationToken cancellationToken = default);

    /// <summary>Прегледът: какво БИ станало. Нищо не е писано — договорът на dry run.</summary>
    Task<Result<ImportDryRunResult>> DryRunAsync(
        Guid runId,
        ImportSettingsRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>Записва настройките, маркира „върви“ и нарежда фоновата задача.</summary>
    Task<Result<ImportRunDto>> StartAsync(
        Guid runId,
        ImportSettingsRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>Състоянието и прогресът — панелът го опитва периодично.</summary>
    Task<Result<ImportRunDto>> GetAsync(Guid runId, CancellationToken cancellationToken = default);

    /// <summary>Последните пускове, новите първи — за изгледа „Експорти“.</summary>
    Task<IReadOnlyList<ImportRunListItem>> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>Грешките и предупрежденията по ред — отчетът, който се сваля.</summary>
    Task<Result<IReadOnlyList<ImportErrorDto>>> ErrorsAsync(
        Guid runId,
        CancellationToken cancellationToken = default);

    /// <summary>Моли вървящ импорт да спре на границата между два продукта.</summary>
    Task<Result<ImportRunDto>> CancelAsync(Guid runId, CancellationToken cancellationToken = default);
}
