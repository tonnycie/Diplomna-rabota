namespace Pero.Application.Catalog;

// --- Групи --------------------------------------------------------------

public record AttributeGroupItem(Guid Id, string Name, int SortOrder, int AttributeCount);

public record AttributeGroupCreateRequest(string Name);

/// <summary>Празен `SortOrder` значи „остави както е“.</summary>
public record AttributeGroupUpdateRequest(string Name, int? SortOrder);

public record AttributeGroupReorderRequest(IReadOnlyList<Guid> Ids);

// --- Стойности ----------------------------------------------------------

public record AttributeValueItem(
    Guid Id,
    Guid AttributeId,
    string Name,
    string? ShortLabel,
    string Slug,
    string? SwatchHex,
    string? SwatchHex2,
    Guid? SwatchMediaAssetId,
    string? Description,
    int SortOrder,
    bool IsActive);

public record AttributeValueCreateRequest(
    string Name,
    string? ShortLabel,
    string? Slug,
    string? SwatchHex,
    string? SwatchHex2,
    Guid? SwatchMediaAssetId,
    string? Description,
    bool IsActive = true);

public record AttributeValueUpdateRequest(
    string Name,
    string? ShortLabel,
    string? Slug,
    string? SwatchHex,
    string? SwatchHex2,
    Guid? SwatchMediaAssetId,
    string? Description,
    int? SortOrder,
    bool IsActive);

/// <summary>
/// Ред от таблицата „Конфигуриране на термини“. Описанието е ЦЯЛОТО, не
/// отрязано: поп-ъпът за редакция се пълни от реда, а отрязан текст би се
/// записал отрязан. Панелът го реже само визуално.
/// </summary>
public record AttributeValueRow(
    Guid Id,
    Guid AttributeId,
    string Name,
    string? ShortLabel,
    string Slug,
    string? SwatchHex,
    string? SwatchHex2,
    Guid? SwatchMediaAssetId,
    string? Description,
    int SortOrder,
    bool IsActive,

    // Уникални продукти, свързани със стойността през КОЙТО И ДА Е от двата
    // пътя — спецификация или ос на вариант — без кошчето.
    int ProductCount);

public class AttributeValueTableQuery
{
    /// <summary>Търси в името, краткия етикет и адреса, без регистър.</summary>
    public string? Search { get; set; }

    /// <summary>Празно значи редът на речника: по <c>SortOrder</c>.</summary>
    public string? Sort { get; set; }

    public bool Desc { get; set; }

    public int Page { get; set; } = 1;

    public int PageSize { get; set; } = 25;
}

public static class AttributeValueSortFields
{
    public const string Name = "name";
    public const string Count = "count";

    public static readonly string[] All = [Name, Count];
}

/// <summary>Масово действие върху списък стойности (термини).</summary>
public record AttributeValueBulkRequest(string Action, IReadOnlyList<Guid> Ids);

/// <summary>Пропуснат ред от масово действие — с причината, на български.</summary>
public record AttributeValueBulkSkipped(Guid Id, string Name, string Reason);

/// <summary>
/// Отчетът на масовото действие: колко минаха и кой ред защо е пропуснат.
/// Нарочно 200, не 409: частичният успех е очакваният изход — стойност в
/// употреба се пропуска, а панелът показва отчета, не грешка.
/// </summary>
public record AttributeValueBulkResult(
    int Succeeded,
    IReadOnlyList<AttributeValueBulkSkipped> Skipped);

/// <summary>
/// Засега само изтриване: скриването е една отметка в поп-ъпа, а друго масово
/// действие върху термини няма. Низ като при категориите, за да е един
/// шаблонът на панела.
/// </summary>
public static class AttributeValueBulkActions
{
    public const string Delete = "iztriy";

    public static readonly string[] All = [Delete];
}

/// <summary>
/// Подредбата идва цяла, не по един ред. Частичната оставя дупки и две
/// стойности с един номер — а при перата редът е смисъл: EF · F · M · B · BB.
/// </summary>
public record AttributeValueReorderRequest(IReadOnlyList<Guid> Ids);

// --- Атрибути -----------------------------------------------------------

public record AttributeListItem(
    Guid Id,
    string Name,
    string Slug,
    string InputKind,
    Guid? AttributeGroupId,
    string? GroupName,
    bool IsVariantAxis,
    bool IsFilterable,
    string? Unit,
    int ValueCount,

    // Колоната „Термини“: първите имена от речника, съединени с „, “ и
    // отрязани сървърно на граница на цяло име (~100 знака). Null при вид
    // без речник или празен речник.
    string? ValuesPreview,

    // Има ли стойности отвъд прегледа — панелът тогава добавя „…“.
    bool ValuesPreviewMore,

    int SortOrder,
    bool IsActive,
    DateTimeOffset CreatedAt);

public record AttributeDetail(
    Guid Id,
    string Name,
    string Slug,
    string InputKind,
    Guid? AttributeGroupId,
    string? GroupName,
    bool IsVariantAxis,
    bool IsFilterable,
    string? HelpText,
    string? Unit,
    int SortOrder,
    bool IsActive,

    // Носи ли този вид речник от стойности: панелът по това решава дали да
    // показва таба със стойности.
    bool AllowsValues,

    // Може ли този вид да е ос: панелът изключва отметката, когато не може,
    // вместо да я остави и да получи 400.
    bool CanBeVariantAxis,

    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt,
    IReadOnlyList<AttributeValueItem> Values);

public record AttributeCreateRequest(
    Guid? AttributeGroupId,
    string Name,
    string? Slug,
    string InputKind,
    bool IsVariantAxis,
    bool IsFilterable,
    string? HelpText,
    string? Unit,
    bool IsActive = true);

public record AttributeUpdateRequest(
    Guid? AttributeGroupId,
    string Name,
    string? Slug,
    string InputKind,
    bool IsVariantAxis,
    bool IsFilterable,
    string? HelpText,
    string? Unit,
    int? SortOrder,
    bool IsActive);

public class AttributeQuery
{
    /// <summary>Търси в името и в адреса.</summary>
    public string? Search { get; set; }

    /// <summary>Вид на въвеждане: `Select`, `Swatch`, `Number`…</summary>
    public string? Kind { get; set; }

    public Guid? GroupId { get; set; }

    public bool? IsVariantAxis { get; set; }

    public bool? IsFilterable { get; set; }

    public bool? IsActive { get; set; }

    public string? Sort { get; set; }

    public bool Desc { get; set; }

    public int Page { get; set; } = 1;

    public int PageSize { get; set; } = 25;
}

public static class AttributeSortFields
{
    public const string Name = "name";
    public const string Slug = "slug";
    public const string Kind = "kind";
    public const string SortOrder = "sortOrder";
    public const string Values = "values";
    public const string CreatedAt = "createdAt";

    public static readonly string[] All = [Name, Slug, Kind, SortOrder, Values, CreatedAt];
}
