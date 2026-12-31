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

    /// <summary>Поисканото групиране; непозволеното пада до подразбирането.</summary>
    public string? Group { get; init; }
}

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
public record RevenueReportSummary(
    DateOnly Today,
    ReportRange Period,
    ReportRange Comparison,
    string Group,
    IReadOnlyList<string> AllowedGroups,
    RevenueCards Cards,
    IReadOnlyList<RevenuePointDto> Points,
    IReadOnlyList<RevenuePointDto> ComparisonPoints,
    RevenueTotals Totals);
