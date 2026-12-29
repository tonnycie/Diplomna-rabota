namespace Pero.Application.Imports;

/// <summary>Целево поле на импорта — ред в дропдауна на съпоставянето.</summary>
public sealed record ImportField(string Key, string Label);

/// <summary>
/// Една колона от качения файл: къде е, как се казва, какво предлага
/// разпознаването и първите ѝ непразни стойности — прегледът с примери.
/// </summary>
public sealed record ImportFileColumn(
    int Index,
    string Header,
    string? SuggestedField,
    string[] Samples);

/// <summary>Отговорът на качването: какво разпознахме и какво да покаже прозорецът.</summary>
public sealed record ImportUploadResult(
    Guid RunId,
    string FileName,
    string Source,
    int TotalRows,
    ImportFileColumn[] Columns,
    ImportField[] Fields);

/// <summary>Съпоставяне: колона по индекс → ключ на наше поле (null = не импортирай).</summary>
public sealed record ImportMapEntry(int Index, string? Field);

/// <summary>Настройките на прегледа и на пускането — едни и същи.</summary>
/// <param name="Source">Източникът; празно = разпознатият при качването.</param>
/// <param name="Currency">Валутата на файла: EUR или BGN (решение 9).</param>
/// <param name="Mapping">Съпоставянето; празно = предложеното при качването.</param>
public sealed record ImportSettingsRequest(
    string? Source = null,
    string? Currency = null,
    ImportMapEntry[]? Mapping = null);

/// <summary>Ред от прегледа: какво ще стане с този продукт.</summary>
public sealed record ImportRowPreview(
    int RowNumber,
    string Action,
    string Name,
    string? Sku,
    string? Note);

/// <summary>Грешка или предупреждение по ред.</summary>
public sealed record ImportErrorDto(int RowNumber, string Message, bool Warning, string RawRow);

/// <summary>
/// Резултатът от прегледа (dry run): броячите, примерните редове и първите
/// грешки. НИЩО не е писано — това е договорът на прегледа.
/// </summary>
public sealed record ImportDryRunResult(
    int TotalRows,
    int TotalProducts,
    int WillCreate,
    int WillUpdate,
    int WillSkip,
    int RowErrors,
    ImportRowPreview[] Preview,
    ImportErrorDto[] Errors,
    string[] NewCategories,
    string[] NewBrands,
    string[] NewTags);

/// <summary>Създаденото покрай импорта — скрито, за преглед от собственика (решение 6).</summary>
public sealed record ImportReportDto(
    string[] CreatedCategories,
    string[] CreatedBrands,
    string[] CreatedTags,
    string[] CreatedSeries);

/// <summary>Състоянието на един импорт — каквото панелът опитва периодично.</summary>
public sealed record ImportRunDto(
    Guid Id,
    string Source,
    string FileName,
    string Status,
    string Currency,
    DateTimeOffset CreatedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? FinishedAt,
    int TotalRows,
    int TotalProducts,
    int Created,
    int Updated,
    int Skipped,
    int Errors,
    int ImagesDownloaded,
    int ImagesFailed,
    int Processed,
    ImportReportDto? Report);

public sealed record ImportRunListItem(
    Guid Id,
    string Source,
    string FileName,
    string Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset? FinishedAt,
    int TotalProducts,
    int Created,
    int Updated,
    int Skipped,
    int Errors);
