namespace Pero.Application.Exports;

/// <summary>
/// Една колона, както профилът я пази: ключ от регистъра, името ѝ във файла
/// (Product_ID → ID) и дали е включена. Списъкът е ПОДРЕДЕН — редът на
/// колоните във файла е редът тук.
/// </summary>
public sealed record ExportColumnChoice(string Key, string FileName, bool Included);

/// <summary>
/// Филтрите на експорта. Null списък значи „без филтър“, не „нищо“.
/// </summary>
/// <param name="CategoryIds">Категории — винаги с подкатегориите им (както дървото в панела).</param>
/// <param name="Kinds">Петте типа продукти (имена на ProductKind).</param>
/// <param name="Status">
/// „published“ (само публикуваните), „all“ (всичко без кошчето) или име на
/// конкретен статус. Null = „all“. Кошчето не излиза никога.
/// </param>
/// <param name="IncludeOutOfStock">
/// Дали изчерпаните влизат. По подразбиране да — експортът е пренос; „не“ е
/// за списъците към хора.
/// </param>
public sealed record ExportFilters(
    Guid[]? CategoryIds = null,
    string[]? Kinds = null,
    string? Status = null,
    bool IncludeOutOfStock = true);

/// <summary>Настройките на един експорт — от профил или подадени направо.</summary>
public sealed record ExportSettings(
    string Template,
    string Format,
    IReadOnlyList<ExportColumnChoice> Columns,
    ExportFilters Filters,
    bool IncludeMeta);

/// <summary>
/// Заявката към `POST /api/products/export`: или профил по ид, или настройки
/// в място. Подадени и двете, настройките печелят — прозорецът праща каквото
/// човекът е донагласил СЛЕД зареждането на профила.
/// </summary>
public sealed record ExportRequest(
    Guid? ProfileId = null,
    string? Template = null,
    string? Format = null,
    ExportColumnChoice[]? Columns = null,
    ExportFilters? Filters = null,
    bool? IncludeMeta = null);

/// <summary>Готовият файл за сваляне.</summary>
public sealed record ExportFileResult(
    string FileName,
    string ContentType,
    byte[] Bytes,
    int Rows,
    int Products);

/// <summary>Ред от списъка с налични колони — за прозореца.</summary>
/// <param name="Key">Ключът от регистъра.</param>
/// <param name="Name">Името по подразбиране за избрания шаблон.</param>
/// <param name="Meta">Мета/SEO колона — влиза само при „мета: да“.</param>
/// <param name="Dynamic">Колона-чадър (атрибутите), разгъва се при генериране.</param>
public sealed record ExportColumnInfo(string Key, string Name, bool Meta, bool Dynamic);

/// <summary>Запазен профил, както панелът го чете.</summary>
public sealed record ExportProfileDto(
    Guid Id,
    string Name,
    string Template,
    string Format,
    ExportColumnChoice[] Columns,
    ExportFilters Filters,
    bool IncludeMeta,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt);

/// <summary>Създаване или промяна на профил — все същите полета.</summary>
public sealed record ExportProfileSaveRequest(
    string Name,
    string Template,
    string Format,
    ExportColumnChoice[] Columns,
    ExportFilters? Filters,
    bool IncludeMeta);
