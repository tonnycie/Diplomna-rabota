using Pero.Domain.Reports;
using Pero.Domain.Stock;

namespace Pero.Application.Reports;

/// <summary>Файлът на „Анализи → Вариации“ (задача „Анализи → четири справки“, Етап 5).</summary>
public static class VariationReportExport
{
    /// <summary>Статусът с думите на `ProduktNalichnost.tsx`.</summary>
    public static string StatusVTekst(string sastoyanie) => sastoyanie switch
    {
        StockState.Low => "На привършване",
        StockState.OutOfStock => "Изчерпан",
        _ => "В наличност",
    };

    /// <summary>Колоните в реда на екрана; заглавието е винаги във файла.</summary>
    public static IReadOnlyList<ReportColumn<VariationReportRow, VariationReportTotals>> Koloni() =>
    [
        new("name", "Заглавие на продукта", ReportColumnKind.Text, red => red.Name, sbor => $"Общо: {ReportText.Broy(sbor.Variations, "вариация", "вариации")}"),
        new("sku", "Код", ReportColumnKind.Text, red => red.Sku ?? string.Empty, _ => string.Empty),
        new("items", "Разпродадени продукти", ReportColumnKind.Integer, red => red.Items, sbor => sbor.Items),
        new("net", "Чисти продажби (без ДДС)", ReportColumnKind.Money, red => red.Net, sbor => sbor.Net),
        new("orders", "Поръчки", ReportColumnKind.Integer, red => red.Orders, sbor => sbor.Orders),
        new("status", "Статус", ReportColumnKind.Text, red => StatusVTekst(red.StockState), _ => string.Empty),

        // Без следене е „Не се следи“ — текст в числовата колона, както в „Продукти“.
        new("stock", "Наличност", ReportColumnKind.Integer, red => red.TracksStock ? red.Stock : "Не се следи", _ => string.Empty),
    ];

    public static (ReportTable? Tablica, string? Nepoznata) Tablica(VariationReportAll danni, IReadOnlyList<string>? kolonite)
    {
        var (koloni, nepoznata) = ReportTables.Izberi(Koloni(), kolonite);

        if (nepoznata is not null)
        {
            return (null, nepoznata);
        }

        IReadOnlyList<string> belezhki = danni.SelectedProducts > 0
            ? [$"Избрани вариации: {danni.SelectedProducts}"]
            : danni.Model is { } model
                ? [$"Модел: {model}"]
                : danni.Search is { } tarsene
                    ? [$"Търсене: „{tarsene}“"]
                    : [];

        var sbor = danni.Totals;

        return (ReportTables.Sglobi(
            "Вариации",
            ReportText.Obhvat(danni.Period.From, danni.Period.To),
            belezhki,
            string.Join(" · ",
                ReportText.Broy(sbor.Variations, "вариация", "вариации"),
                ReportText.Broy(sbor.Items, "бройка", "бройки"),
                $"{ReportText.Pari(sbor.Net)} чисти продажби",
                ReportText.Broy(sbor.Orders, "поръчка", "поръчки")),
            koloni,
            danni.Items,
            sbor), null);
    }
}
