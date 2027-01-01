using Pero.Domain.Reports;

namespace Pero.Application.Reports;

/// <summary>Файлът на „Анализи → Категории“ (задача „Анализи → четири справки“, Етап 5).</summary>
public static class CategoryReportExport
{
    /// <summary>Бележката в PDF: сборът на редовете е по-голям от „Общо“ нарочно.</summary>
    public const string BelezhkaZaSbora = "Продажба в няколко категории се брои във всяка. „Общо“ я брои веднъж.";

    /// <summary>Колоните в реда на екрана; категорията е винаги във файла.</summary>
    public static IReadOnlyList<ReportColumn<CategoryReportRow, CategoryReportTotals>> Koloni() =>
    [
        new("category", "Категория", ReportColumnKind.Text, red => string.Join(" › ", red.Path), sbor => $"Общо: {ReportText.Broy(sbor.Categories, "категория", "категории")}"),
        new("items", "Разпродадени продукти", ReportColumnKind.Integer, red => red.Items, sbor => sbor.Items),
        new("net", "Чисти продажби (без ДДС)", ReportColumnKind.Money, red => red.Net, sbor => sbor.Net),
        new("products", "Продукти", ReportColumnKind.Integer, red => red.Products, sbor => sbor.Products),
        new("orders", "Поръчки", ReportColumnKind.Integer, red => red.Orders, sbor => sbor.Orders),
    ];

    public static (ReportTable? Tablica, string? Nepoznata) Tablica(CategoryReportAll danni, IReadOnlyList<string>? kolonite)
    {
        var (koloni, nepoznata) = ReportTables.Izberi(Koloni(), kolonite);

        if (nepoznata is not null)
        {
            return (null, nepoznata);
        }

        var belezhki = new List<string>();

        if (danni.SelectedCategories > 0)
        {
            belezhki.Add($"Избрани категории: {danni.SelectedCategories}");
        }
        else if (danni.Search is { } tarsene)
        {
            belezhki.Add($"Търсене: „{tarsene}“");
        }

        // Excel и CSV са без бележки: там ги няма и при другите справки.
        belezhki.Add(BelezhkaZaSbora);

        var sbor = danni.Totals;

        return (ReportTables.Sglobi(
            "Категории",
            ReportText.Obhvat(danni.Period.From, danni.Period.To),
            belezhki,
            string.Join(" · ",
                ReportText.Broy(sbor.Categories, "категория", "категории"),
                ReportText.Broy(sbor.Items, "бройка", "бройки"),
                $"{ReportText.Pari(sbor.Net)} чисти продажби",
                ReportText.Broy(sbor.Products, "продукт", "продукта"),
                ReportText.Broy(sbor.Orders, "поръчка", "поръчки")),
            koloni,
            danni.Items,
            sbor), null);
    }
}
