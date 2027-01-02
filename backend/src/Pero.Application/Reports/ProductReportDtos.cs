namespace Pero.Application.Reports;

/// <summary>
/// Параметрите на трите заявки за „Анализи → Продукти“. Един обект с
/// `[FromQuery]`: свързването на модела отказва нечетима дата или ид, а
/// валидаторът пази страницата и дължината на търсенето. Кодовете
/// `report.…` идват от услугата, защото `ValidationFilter` ги губи.
/// </summary>
public class ProductReportQuery : IReportSearchQuery
{
    /// <summary>Код от <c>ReportPreset</c>; по подразбиране „Този месец“.</summary>
    public string? Preset { get; init; }

    /// <summary>Само при `custom`.</summary>
    public DateOnly? From { get; init; }

    /// <summary>Само при `custom`.</summary>
    public DateOnly? To { get; init; }

    /// <summary>`year` (по подразбиране) или `period`.</summary>
    public string? Compare { get; init; }

    /// <summary>До пет продукта. Подадени ли са, `Q` се пренебрегва.</summary>
    public List<Guid>? ProductIds { get; init; }

    /// <summary>Търсене като в попъпа: име, адрес, код; без кошчето.</summary>
    public string? Q { get; init; }

    /// <summary>Само за `summary`: поисканото групиране.</summary>
    public string? Group { get; init; }

    public string? Sort { get; init; }

    public bool Desc { get; init; } = true;

    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = 25;
}

/// <summary>Полетата, по които се подрежда таблицата.</summary>
public static class ProductReportSortFields
{
    public const string Items = "items";
    public const string Net = "net";
    public const string Orders = "orders";
    public const string Name = "name";
    public const string Sku = "sku";
    public const string Stock = "stock";

    public static readonly string[] Vsichki = [Items, Net, Orders, Name, Sku, Stock];
}

public static class ProductReportLimits
{
    public const int MaksProdukti = 5;

    public const int MaksTarsene = 100;

    public const int MaksRedoveNaStranica = 200;
}

public record ReportRange(DateOnly From, DateOnly To);

/// <param name="Trend">Едно от `TrendKind`.</param>
/// <param name="Percent">`null` при „ново“ и при две нули.</param>
public record ReportCard(decimal Value, decimal Previous, string Trend, int? Percent)
{
    /// <summary>
    /// Картата „сега срещу преди“, обща за всички справки: стрелката и
    /// процентът са от `Trend`, за да не смята всяка страница своя процент.
    /// </summary>
    public static ReportCard Of(decimal value, decimal previous)
    {
        var trend = Domain.Reports.Trend.Smetni(value, previous);

        return new ReportCard(value, previous, trend.Vid, trend.Procent);
    }

    /// <summary>
    /// Картата без сравнение („От началото“): без стрелка и процент. Не е
    /// `Of(value, 0)` — тогава `Trend` би казал „ново“ срещу измислена нула.
    /// </summary>
    public static ReportCard BezSravnenie(decimal value) =>
        new(value, 0m, Domain.Reports.TrendKind.Nikakvo, null);

    /// <summary>`Of`, когато има сравнение, и `BezSravnenie`, когато няма.</summary>
    public static ReportCard Of(decimal value, decimal? previous) =>
        previous is { } predi ? Of(value, predi) : BezSravnenie(value);
}

public record ReportCards(ReportCard Items, ReportCard Net, ReportCard Orders);

/// <param name="Hour">Часът 0–23 по българско време; само при `hour`.</param>
public record ReportPointDto(DateOnly Start, DateOnly End, int? Hour, int Items, decimal Net, int Orders);

public record ProductSeries(
    Guid ProductId,
    string Name,
    int Items,
    decimal Net,
    int Orders,
    IReadOnlyList<ReportPointDto> Points);

/// <param name="Comparison">`null` при „От началото“: сравнение няма, а `ComparisonPoints` е празен.</param>
public record ProductReportSummary(
    DateOnly Today,
    ReportRange Period,
    ReportRange? Comparison,
    string Group,
    IReadOnlyList<string> AllowedGroups,
    ReportCards Cards,
    IReadOnlyList<ReportPointDto> Points,
    IReadOnlyList<ReportPointDto> ComparisonPoints,
    IReadOnlyList<ProductSeries> ProductSeries);

/// <param name="Path">Имената от корена до категорията.</param>
public record ReportCategory(Guid Id, IReadOnlyList<string> Path);

/// <param name="ProductId">`null` за ред без продукт в поръчката.</param>
/// <param name="Exists">`false`: продуктът е изтрит; името и кодът са от последната поръчка.</param>
/// <param name="Variations">Колко ДРУГИ продукта има в групата му, без тези в кошчето.</param>
public record ProductReportRow(
    Guid? ProductId,
    string Name,
    string? Sku,
    Guid? ImageMediaAssetId,
    bool Exists,
    bool InTrash,
    int Items,
    decimal Net,
    int Orders,
    IReadOnlyList<ReportCategory> Categories,
    int Variations,
    int Stock,
    bool TracksStock);

/// <param name="Orders">Различни поръчки — може да е по-малко от сбора по редовете.</param>
public record ProductReportTotals(int Products, int Items, decimal Net, int Orders);

public record ProductReportPage(
    IReadOnlyList<ProductReportRow> Items,
    int Total,
    int Page,
    int PageSize,
    ProductReportTotals Totals);

/// <summary>Всички редове и сборът — за изтеглянето.</summary>
/// <param name="SelectedProducts">Колко продукта са избрани изрично (0 — без избор).</param>
/// <param name="Search">Търсенето, ако филтърът е по него.</param>
public record ProductReportAll(
    ReportRange Period,
    IReadOnlyList<ProductReportRow> Items,
    ProductReportTotals Totals,
    int SelectedProducts,
    string? Search);
