namespace Pero.Application.Reports;

/// <summary>
/// Линия на графиката при „Сравнение“ на 2–5 избрани — в „Вариации“ и
/// „Категории“, по образеца на `ProductSeries`.
/// </summary>
/// <param name="Key">Ид-то на избрания продукт или категория.</param>
/// <param name="Name">Името на реда: продуктът или пълният път на категорията.</param>
public record ReportSeries(
    string Key,
    string Name,
    int Items,
    decimal Net,
    int Orders,
    IReadOnlyList<ReportPointDto> Points);

/// <summary>Общите граници на новите справки.</summary>
public static class ReportLimits
{
    /// <summary>Колко се сравняват наведнъж — като продуктите в „Продукти“.</summary>
    public const int MaksIzbrani = ProductReportLimits.MaksProdukti;
}

/// <summary>Общото на таблиците на новите справки: полето за подредба и страницата.</summary>
public static class ReportTablePage
{
    /// <summary>Полето за подредба (празното е подразбирането) или отказ `report.unknown_sort`.</summary>
    public static (string Pole, ReportError? Greshka) Pole(string? sort, string podrazbirane, IReadOnlyCollection<string> vsichki)
    {
        var pole = string.IsNullOrWhiteSpace(sort) ? podrazbirane : sort;

        return vsichki.Contains(pole, StringComparer.Ordinal)
            ? (pole, null)
            : (pole, new ReportError("report.unknown_sort", "По това поле не се подрежда: " + string.Join(" · ", vsichki)));
    }

    /// <summary>Редовете на една страница; страницата започва от 1.</summary>
    public static List<T> Stranica<T>(IEnumerable<T> redove, int stranica, int naStranica) =>
        redove.Skip((stranica - 1) * naStranica).Take(naStranica).ToList();
}
