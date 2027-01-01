namespace Pero.Application.Reports;

/// <summary>
/// Параметрите на „Анализи → Вариации“ (задача „Анализи → четири справки“,
/// 4.1). Вариация е продукт, член на група (Р221). Филтърът е в реда на
/// предимството: `ProductIds`, иначе `ModelOf`, иначе `Q`.
/// </summary>
public class VariationReportQuery : IReportSearchQuery
{
    public string? Preset { get; init; }

    public DateOnly? From { get; init; }

    public DateOnly? To { get; init; }

    public string? Compare { get; init; }

    /// <summary>До пет вариации. Продукт, който не е в група, се пропуска.</summary>
    public List<Guid>? ProductIds { get; init; }

    /// <summary>Ид на продукт: цялата му група („Един модел“).</summary>
    public Guid? ModelOf { get; init; }

    /// <summary>Търсене по име, адрес и код сред членовете на групи, без кошчето.</summary>
    public string? Q { get; init; }

    public string? Group { get; init; }

    public string? Sort { get; init; }

    public bool Desc { get; init; } = true;

    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = 25;
}

/// <summary>Полетата, по които се подрежда „Вариации“ — тези на „Продукти“.</summary>
public static class VariationReportSortFields
{
    public static readonly string[] Vsichki = ProductReportSortFields.Vsichki;
}

/// <param name="Model">Името на продукта от `modelOf` — за чипчето и за PDF.</param>
/// <param name="Series">Линия по вариация при 2–5 избрани.</param>
public record VariationReportSummary(
    DateOnly Today,
    ReportRange Period,
    ReportRange? Comparison,
    string Group,
    IReadOnlyList<string> AllowedGroups,
    ReportCards Cards,
    IReadOnlyList<ReportPointDto> Points,
    IReadOnlyList<ReportPointDto> ComparisonPoints,
    IReadOnlyList<ReportSeries> Series,
    string? Model);

/// <param name="Siblings">Колко други членове има групата, без тези в кошчето.</param>
/// <param name="StockState">`InStock`, `Low` или `OutOfStock` (`StockState`).</param>
/// <param name="TracksStock">`false`: „Не се следи“ — тогава `Stock` не значи нищо.</param>
public record VariationReportRow(
    Guid ProductId,
    string Name,
    string? Sku,
    Guid? ImageMediaAssetId,
    bool InTrash,
    int Items,
    decimal Net,
    int Orders,
    int Siblings,
    string StockState,
    int Stock,
    bool TracksStock);

/// <param name="Orders">Различни поръчки — може да е по-малко от сбора по редовете.</param>
public record VariationReportTotals(int Variations, int Items, decimal Net, int Orders);

public record VariationReportPage(
    IReadOnlyList<VariationReportRow> Items,
    int Total,
    int Page,
    int PageSize,
    VariationReportTotals Totals);

/// <summary>Всички редове и сборът — за изтеглянето; филтърът е за бележката под периода.</summary>
public record VariationReportAll(
    ReportRange Period,
    IReadOnlyList<VariationReportRow> Items,
    VariationReportTotals Totals,
    int SelectedProducts,
    string? Model,
    string? Search);
