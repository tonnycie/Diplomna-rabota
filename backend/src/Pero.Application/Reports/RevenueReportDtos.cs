namespace Pero.Application.Reports;

/// <summary>
/// Параметрите на „Анализи → Приходи“ — значенията, подразбиранията и
/// отказите са тези на „Продукти“. Кодовете `report.…` идват от услугата.
/// </summary>
public class RevenueReportQuery
{
    /// <summary>Код от <c>ReportPreset</c>; по подразбиране „Този месец“.</summary>
    public string? Preset { get; init; }

    /// <summary>Само при `custom`.</summary>
    public DateOnly? From { get; init; }

    /// <summary>Само при `custom`.</summary>
    public DateOnly? To { get; init; }

    /// <summary>`year` (по подразбиране) или `period`.</summary>
    public string? Compare { get; init; }

    /// <summary>
    /// Поисканото групиране. На екрана непозволеното пада до подразбирането; за
    /// файла (`AllAsync`) е отказ `report.unknown_group`, а празното е както на екрана.
    /// </summary>
    public string? Group { get; init; }
}

/// <summary>Един позволен вид ред за файла и колко реда ще има — прозорецът го казва, без да смята.</summary>
/// <param name="Group">`hour`, `day`, `week` или `month`.</param>
public record ReportFileGroup(string Group, int Rows);

/// <summary>Седемте карти. „Поръчки“ няма карта: броят е в `Totals`.</summary>
public record RevenueCards(
    ReportCard Gross,
    ReportCard Returns,
    ReportCard Coupons,
    ReportCard Net,
    ReportCard Vat,
    ReportCard Shipping,
    ReportCard Total);

/// <summary>Една кофа — и точка на графиката, и ред на таблицата.</summary>
/// <param name="Hour">Часът 0–23 по българско време; само при `hour`.</param>
public record RevenuePointDto(
    DateOnly Start,
    DateOnly End,
    int? Hour,
    int Orders,
    decimal Gross,
    decimal Returns,
    decimal Coupons,
    decimal Net,
    decimal Vat,
    decimal Shipping,
    decimal Total);

/// <summary>Сборът за периода — сборният ред и редът „Общо“ във файла.</summary>
/// <param name="Rows">Колко кофи (реда) има таблицата.</param>
public record RevenueTotals(
    int Rows,
    int Orders,
    decimal Gross,
    decimal Returns,
    decimal Coupons,
    decimal Net,
    decimal Vat,
    decimal Shipping,
    decimal Total);

/// <summary>
/// Целият отговор на страницата: картите, графиката и таблицата от една
/// заявка (Р269). Таблицата е `Points`.
/// </summary>
/// <param name="Comparison">`null` при „От началото“: сравнение няма, а `ComparisonPoints` е празен.</param>
/// <param name="FileGroups">Позволените видове ред за файла с броя им (Р276) — не следват графиката.</param>
public record RevenueReportSummary(
    DateOnly Today,
    ReportRange Period,
    ReportRange? Comparison,
    string Group,
    IReadOnlyList<string> AllowedGroups,
    RevenueCards Cards,
    IReadOnlyList<RevenuePointDto> Points,
    IReadOnlyList<RevenuePointDto> ComparisonPoints,
    RevenueTotals Totals,
    IReadOnlyList<ReportFileGroup> FileGroups);

/// <summary>
/// Всички редове на „Приходи“ за периода по избрания вид ред и сборът — за
/// изтеглянето, без сравнението.
/// </summary>
public record RevenueReportAll(
    ReportRange Period,
    string Group,
    IReadOnlyList<RevenuePointDto> Points,
    RevenueTotals Totals);
