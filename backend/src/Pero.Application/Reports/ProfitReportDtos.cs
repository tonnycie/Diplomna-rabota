namespace Pero.Application.Reports;

/// <summary>
/// Параметрите на „Анализи → Печалба“ — същите като на „Приходи“: периодите,
/// сравнението и групирането, отказите `report.…` идват от услугата.
/// </summary>
public class ProfitReportQuery
{
    public string? Preset { get; init; }

    public DateOnly? From { get; init; }

    public DateOnly? To { get; init; }

    public string? Compare { get; init; }

    public string? Group { get; init; }
}

/// <summary>
/// Петте карти (Р325). Данъкът няма стойност по дни (Р328) — затова е в сметката,
/// не в карта.
/// </summary>
public record ProfitCards(
    ReportCard Net,
    ReportCard Shipping,
    ReportCard Cost,
    ReportCard Courier,
    ReportCard Profit);

/// <summary>Една кофа — точка на графиката и ред на таблицата.</summary>
/// <param name="NetWithoutCost">Чистото на продадените без доставна цена (Р326): не влиза в печалбата.</param>
public record ProfitPointDto(
    DateOnly Start,
    DateOnly End,
    int? Hour,
    int Orders,
    decimal Net,
    decimal NetWithoutCost,
    decimal Shipping,
    decimal Cost,
    decimal Courier,
    decimal Profit);

public record ProfitTotals(
    int Rows,
    int Orders,
    decimal Net,
    decimal NetWithoutCost,
    decimal Shipping,
    decimal Cost,
    decimal Courier,
    decimal Profit);

/// <summary>Данъците на една календарна година в периода (Р328).</summary>
public record ProfitTaxYear(
    int Year,
    string LegalForm,
    decimal Profit,
    decimal ProfitRate,
    decimal ProfitTax,
    decimal DividendRate,
    decimal DividendTax,
    bool IsDefault);

/// <summary>Ориентировъчните данъци за целия избран период, без сравнението.</summary>
public record ProfitTaxes(
    IReadOnlyList<ProfitTaxYear> Years,
    decimal ProfitTax,
    decimal DividendTax,
    decimal Left);

public record ProfitMissingProduct(Guid? ProductId, string Name);

/// <summary>Продажбите без доставна цена и поръчките без куриер в периода.</summary>
/// <param name="Products">До 20, по име — продукт без връзка (изтрит) е с празно ид.</param>
public record ProfitMissing(
    int Lines,
    decimal Net,
    int ProductCount,
    IReadOnlyList<ProfitMissingProduct> Products,
    int OrdersWithoutCourier);

/// <summary>
/// Целият отговор на „Печалба“ (Етап 8): картите, графиката, таблицата, сметката
/// и липсващите данни от една заявка.
/// </summary>
/// <param name="Vat">„ДДС“ от „Приходи“ за периода — само за сведение: той не е печалба.</param>
public record ProfitReportSummary(
    DateOnly Today,
    ReportRange Period,
    ReportRange? Comparison,
    string Group,
    IReadOnlyList<string> AllowedGroups,
    IReadOnlyList<ReportFileGroup> FileGroups,
    ProfitCards Cards,
    IReadOnlyList<ProfitPointDto> Points,
    IReadOnlyList<ProfitPointDto> ComparisonPoints,
    ProfitTotals Totals,
    ProfitTaxes Taxes,
    decimal Vat,
    ProfitMissing Missing);

/// <summary>Всички редове за периода по избрания вид ред — за файла, без сравнението.</summary>
public record ProfitReportAll(
    ReportRange Period,
    string Group,
    IReadOnlyList<ProfitPointDto> Points,
    ProfitTotals Totals);

/// <summary>Колко празни полета „Попълни липсващите“ е попълнил.</summary>
public record ProfitFillResult(int Lines, int Orders);
