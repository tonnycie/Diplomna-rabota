namespace Pero.Application.Reports;

/// <summary>
/// Параметрите на „Анализи → Поръчки“ (задача „Анализи → четири справки“,
/// Етап 3). Периодът, сравнението и групирането са като в „Продукти“;
/// `Show` е филтърът „Показване“. Кодовете `report.…` идват от услугата.
/// </summary>
public class OrderReportQuery : IReportPageQuery
{
    /// <summary>Код от <c>ReportPreset</c>; по подразбиране „Този месец“.</summary>
    public string? Preset { get; init; }

    /// <summary>Само при `custom`.</summary>
    public DateOnly? From { get; init; }

    /// <summary>Само при `custom`.</summary>
    public DateOnly? To { get; init; }

    /// <summary>`year` (по подразбиране) или `period`.</summary>
    public string? Compare { get; init; }

    /// <summary>Само за `summary`: поисканото групиране.</summary>
    public string? Group { get; init; }

    /// <summary>Едно от <see cref="OrderReportShow"/>; по подразбиране `all`.</summary>
    public string? Show { get; init; }

    /// <summary>`date` (по подразбиране), `items` или `net`.</summary>
    public string? Sort { get; init; }

    public bool Desc { get; init; } = true;

    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = 25;
}

/// <summary>„Показване“: кои поръчки влизат — в картите, графиката, редовете, сбора и файла.</summary>
public static class OrderReportShow
{
    public const string All = "all";

    /// <summary>С купон или само с текст на код.</summary>
    public const string Coupon = "coupon";

    /// <summary>Типът на клиента към деня на поръчката (решение 1).</summary>
    public const string New = "new";

    public const string Returning = "returning";

    public const string Regular = "regular";

    public static readonly string[] Vsichki = [All, Coupon, New, Returning, Regular];
}

/// <summary>Полетата, по които се подрежда таблицата на „Поръчки“.</summary>
public static class OrderReportSortFields
{
    public const string Date = "date";
    public const string Items = "items";
    public const string Net = "net";

    public static readonly string[] Vsichki = [Date, Items, Net];
}

/// <summary>Четирите карти. Средните са с процент от незакръглените стойности (решение 3).</summary>
public record OrderReportCards(ReportCard Orders, ReportCard Net, ReportCard AverageNet, ReportCard AverageItems);

/// <summary>Една точка на графиката: поръчки, бройки, чисти и двете средни — сметнати за самата кофа.</summary>
/// <param name="Hour">Часът 0–23 по българско време; само при `hour`.</param>
public record OrderReportPointDto(
    DateOnly Start,
    DateOnly End,
    int? Hour,
    int Orders,
    int Items,
    decimal Net,
    decimal AverageNet,
    decimal AverageItems);

/// <param name="Comparison">`null` при „От началото“: сравнение няма, а `ComparisonPoints` е празен.</param>
public record OrderReportSummary(
    DateOnly Today,
    ReportRange Period,
    ReportRange? Comparison,
    string Group,
    IReadOnlyList<string> AllowedGroups,
    OrderReportCards Cards,
    IReadOnlyList<OrderReportPointDto> Points,
    IReadOnlyList<OrderReportPointDto> ComparisonPoints);

/// <summary>Продукт в поръчката: името от поръчката (Р122) и общата бройка (2.6).</summary>
public record OrderReportProduct(string Name, int Quantity);

/// <summary>
/// Ред на таблицата — една поръчка. Името, имейлът и телефонът на клиента не
/// влизат (решение 9).
/// </summary>
/// <param name="Date">Българският ден на поръчката.</param>
/// <param name="CustomerType">`New`, `Returning` или `Regular` — към деня на поръчката.</param>
/// <param name="CouponCode">Текстът на кода, както е в поръчката; `null` без код.</param>
public record OrderReportRow(
    Guid OrderId,
    DateOnly Date,
    string Number,
    string CustomerType,
    IReadOnlyList<OrderReportProduct> Products,
    int Items,
    string? CouponCode,
    decimal Net);

/// <param name="Customers">Различни имейли.</param>
/// <param name="Products">Различни продукти по ключа на „Продукти“.</param>
/// <param name="Coupons">Различни кодове: по купона, а без него — по текста (решение 7).</param>
public record OrderReportTotals(int Orders, int Customers, int Products, int Items, int Coupons, decimal Net);

public record OrderReportPage(
    IReadOnlyList<OrderReportRow> Items,
    int Total,
    int Page,
    int PageSize,
    OrderReportTotals Totals);

/// <summary>Всички редове и сборът — за изтеглянето.</summary>
/// <param name="Show">Филтърът „Показване“ — под периода в PDF.</param>
public record OrderReportAll(
    ReportRange Period,
    IReadOnlyList<OrderReportRow> Items,
    OrderReportTotals Totals,
    string Show);
