namespace Pero.Application.Reports;

/// <summary>
/// Параметрите на „Анализи → Категории“ (задача „Анализи → четири справки“,
/// 4.2): `CategoryIds`, иначе `Q` по собственото име на категорията.
/// </summary>
public class CategoryReportQuery : IReportSearchQuery
{
    public string? Preset { get; init; }

    public DateOnly? From { get; init; }

    public DateOnly? To { get; init; }

    public string? Compare { get; init; }

    /// <summary>До пет категории. Несъществуваща (стара връзка) се пропуска.</summary>
    public List<Guid>? CategoryIds { get; init; }

    public string? Q { get; init; }

    public string? Group { get; init; }

    public string? Sort { get; init; }

    public bool Desc { get; init; } = true;

    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = 25;
}

/// <summary>Полетата, по които се подрежда „Категории“; `name` е по пълния път.</summary>
public static class CategoryReportSortFields
{
    public const string Items = "items";
    public const string Net = "net";
    public const string Products = "products";
    public const string Orders = "orders";
    public const string Name = "name";

    public static readonly string[] Vsichki = [Items, Net, Products, Orders, Name];
}

/// <summary>
/// Картите и точките са за ОБЕДИНЕНИЕТО на показаните категории — всяка
/// продажба веднъж (решение 5).
/// </summary>
/// <param name="Series">Линия по категория при 2–5 избрани.</param>
public record CategoryReportSummary(
    DateOnly Today,
    ReportRange Period,
    ReportRange? Comparison,
    string Group,
    IReadOnlyList<string> AllowedGroups,
    ReportCards Cards,
    IReadOnlyList<ReportPointDto> Points,
    IReadOnlyList<ReportPointDto> ComparisonPoints,
    IReadOnlyList<ReportSeries> Series);

/// <param name="CategoryId">`null` за „Без категория“ — продуктите, които ги няма в каталога.</param>
/// <param name="Path">Имената от корена до категорията; за „Без категория“ — само това.</param>
/// <param name="Products">Различни продукти.</param>
/// <param name="Orders">Различни поръчки.</param>
public record CategoryReportRow(
    Guid? CategoryId,
    IReadOnlyList<string> Path,
    int Items,
    decimal Net,
    int Products,
    int Orders);

/// <summary>Сборът е обединението — всяка продажба веднъж, затова е по-малко от сбора на редовете.</summary>
/// <param name="Categories">Показаните категории, без „Без категория“.</param>
public record CategoryReportTotals(int Categories, int Items, decimal Net, int Products, int Orders);

public record CategoryReportPage(
    IReadOnlyList<CategoryReportRow> Items,
    int Total,
    int Page,
    int PageSize,
    CategoryReportTotals Totals);

public record CategoryReportAll(
    ReportRange Period,
    IReadOnlyList<CategoryReportRow> Items,
    CategoryReportTotals Totals,
    int SelectedCategories,
    string? Search);
