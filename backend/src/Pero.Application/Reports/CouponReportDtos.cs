namespace Pero.Application.Reports;

/// <summary>
/// Параметрите на „Анализи → Кодове за отстъпка“ (задача „Анализи → четири
/// справки“, 4.3): `Keys`, иначе `Q` по кода и вътрешното име.
/// </summary>
public class CouponReportQuery : IReportSearchQuery
{
    public string? Preset { get; init; }

    public DateOnly? From { get; init; }

    public DateOnly? To { get; init; }

    public string? Compare { get; init; }

    /// <summary>До пет ключа от `CouponReportRow.Key`. Несъществуващ се пропуска.</summary>
    public List<string>? Keys { get; init; }

    public string? Q { get; init; }

    public string? Group { get; init; }

    public string? Sort { get; init; }

    public bool Desc { get; init; } = true;

    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = 25;
}

/// <summary>Полетата, по които се подрежда „Кодове за отстъпка“.</summary>
public static class CouponReportSortFields
{
    public const string Orders = "orders";
    public const string Returned = "returned";
    public const string Amount = "amount";
    public const string Code = "code";

    public static readonly string[] Vsichki = [Orders, Returned, Amount, Code];
}

/// <param name="Orders">Поръчки с код, без отказаните и върнатите.</param>
/// <param name="Amount">
/// Колко са свалили кодовете, без ДДС и С върнатите — същото число като
/// „Отстъпки от купони“ в „Приходи“ (решение 8).
/// </param>
public record CouponReportCards(ReportCard Orders, ReportCard Amount);

/// <param name="Hour">Часът 0–23 по българско време; само при `hour`.</param>
public record CouponReportPointDto(DateOnly Start, DateOnly End, int? Hour, int Orders, int Returned, decimal Amount);

/// <summary>Линия по код при 2–5 избрани.</summary>
public record CouponReportSeries(
    string Key,
    string Name,
    int Orders,
    int Returned,
    decimal Amount,
    IReadOnlyList<CouponReportPointDto> Points);

public record CouponReportSummary(
    DateOnly Today,
    ReportRange Period,
    ReportRange? Comparison,
    string Group,
    IReadOnlyList<string> AllowedGroups,
    CouponReportCards Cards,
    IReadOnlyList<CouponReportPointDto> Points,
    IReadOnlyList<CouponReportPointDto> ComparisonPoints,
    IReadOnlyList<CouponReportSeries> Series);

/// <summary>
/// Ред — един купон (по `Order.CouponId`), а без купон — един текст (решение
/// 7). Преименуваният код е един ред с днешното си име. Без запис на купона
/// `Name`, `Kind`, `Value`, `ValidFrom`, `ValidTo` и `State` са `null`.
/// </summary>
/// <param name="Key">Непрозрачен низ, който панелът връща при избор.</param>
/// <param name="Code">Днешният код; без запис — текстът от поръчките.</param>
/// <param name="Name">Вътрешното име от „Купони“.</param>
/// <param name="Orders">Без отказаните и върнатите.</param>
/// <param name="Returned">Поръчките с този код със състояние „Върната“.</param>
/// <param name="Amount">Намалението без ДДС, с върнатите.</param>
/// <param name="Kind">`Percent` или `Amount`.</param>
/// <param name="Value">Дроб при процент, евро при сума.</param>
/// <param name="State">`valid`, `not_started`, `expired`, `disabled` или `exhausted` — днес.</param>
public record CouponReportRow(
    string Key,
    string Code,
    string? Name,
    int Orders,
    int Returned,
    decimal Amount,
    string? Kind,
    decimal? Value,
    DateTimeOffset? ValidFrom,
    DateTimeOffset? ValidTo,
    string? State);

/// <param name="Coupons">Различните кодове по решение 7.</param>
public record CouponReportTotals(int Coupons, int Orders, int Returned, decimal Amount);

public record CouponReportPage(
    IReadOnlyList<CouponReportRow> Items,
    int Total,
    int Page,
    int PageSize,
    CouponReportTotals Totals);

public record CouponReportAll(
    ReportRange Period,
    IReadOnlyList<CouponReportRow> Items,
    CouponReportTotals Totals,
    int SelectedCoupons,
    string? Search);
