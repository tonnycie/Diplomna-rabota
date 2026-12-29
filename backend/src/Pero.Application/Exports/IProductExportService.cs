using Pero.Application.Common.Models;
using Pero.Domain.Exports;

namespace Pero.Application.Exports;

/// <summary>Генераторът на стандартния експорт: настройки → файл за сваляне.</summary>
public interface IProductExportService
{
    /// <summary>
    /// Наличните колони за шаблон, в реда и с имената му по подразбиране —
    /// прозорецът ги показва за отмятане и преименуване.
    /// </summary>
    IReadOnlyList<ExportColumnInfo> Columns(ExportTemplate template);

    /// <summary>
    /// Генерира файла по настройките (от профил или подадени направо) и пише
    /// ред в одитния дневник.
    /// </summary>
    Task<Result<ExportFileResult>> GenerateAsync(
        ExportRequest request,
        CancellationToken cancellationToken = default);
}
