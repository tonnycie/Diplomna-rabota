using Pero.Domain.Orders;
using Pero.Domain.Reports;

namespace Pero.Application.Reports;

/// <summary>
/// Файлът на „Анализи → Поръчки“ (задача „Анализи → четири справки“, Етап 5):
/// колоните на едно място, по образеца на `ReportExportService.KoloniNaProduktite`.
/// Името, имейлът и телефонът на клиента не влизат (решение 9).
/// </summary>
public static class OrderReportExport
{
    /// <summary>Типът на клиента с думите на екрана.</summary>
    public static string TipVTekst(string tip) => tip switch
    {
        CustomerCategory.Regular => "Редовен",
        CustomerCategory.Returning => "Връщащ се",
        _ => "Нов",
    };

    /// <summary>Филтърът „Показване“ под периода в PDF.</summary>
    public static string? PokazvaneVTekst(string pokazvane) => pokazvane switch
    {
        OrderReportShow.Coupon => "с код за отстъпка",
        OrderReportShow.New => "нови клиенти",
        OrderReportShow.Returning => "връщащи се клиенти",
        OrderReportShow.Regular => "редовни клиенти",
        _ => null,
    };

    /// <summary>„Писалка × 3“ при повече от една бройка; продуктите — с „ | “ помежду им.</summary>
    public static string ProduktiVTekst(IEnumerable<OrderReportProduct> produkti) =>
        string.Join(" | ", produkti.Select(produkt => produkt.Quantity > 1 ? $"{produkt.Name} × {produkt.Quantity}" : produkt.Name));

    /// <summary>Колоните в реда на екрана; „Дата“ е винаги във файла.</summary>
    public static IReadOnlyList<ReportColumn<OrderReportRow, OrderReportTotals>> Koloni() =>
    [
        new("date", "Дата", ReportColumnKind.Date, red => red.Date, sbor => $"Общо: {ReportText.Broy(sbor.Orders, "поръчка", "поръчки")}"),
        new("number", "Поръчка", ReportColumnKind.Text, red => red.Number, _ => string.Empty),
        new("customerType", "Тип на клиента", ReportColumnKind.Text, red => TipVTekst(red.CustomerType), _ => string.Empty),
        new("products", "Продукти", ReportColumnKind.Text, red => ProduktiVTekst(red.Products), _ => string.Empty),
        new("items", "Разпродадени продукти", ReportColumnKind.Integer, red => red.Items, sbor => sbor.Items),

        // Поръчка без код е празна клетка; „—“ пише PDF-ът, както „Код“ в „Продукти“.
        new("coupon", "Код за отстъпка", ReportColumnKind.Text, red => red.CouponCode ?? string.Empty, _ => string.Empty),
        new("net", "Чисти продажби (без ДДС)", ReportColumnKind.Money, red => red.Net, sbor => sbor.Net),
    ];

    /// <summary>Таблицата на файла — чиста функция.</summary>
    public static (ReportTable? Tablica, string? Nepoznata) Tablica(OrderReportAll danni, IReadOnlyList<string>? kolonite)
    {
        var (koloni, nepoznata) = ReportTables.Izberi(Koloni(), kolonite);

        if (nepoznata is not null)
        {
            return (null, nepoznata);
        }

        var sbor = danni.Totals;
        IReadOnlyList<string> belezhki = PokazvaneVTekst(danni.Show) is { } pokazani ? [$"Показани: {pokazani}"] : [];

        return (ReportTables.Sglobi(
            "Поръчки",
            ReportText.Obhvat(danni.Period.From, danni.Period.To),
            belezhki,
            string.Join(" · ",
                ReportText.Broy(sbor.Orders, "поръчка", "поръчки"),
                ReportText.Broy(sbor.Customers, "клиент", "клиенти"),
                ReportText.Broy(sbor.Products, "продукт", "продукта"),
                ReportText.Broy(sbor.Items, "бройка", "бройки"),
                ReportText.Broy(sbor.Coupons, "код", "кода"),
                $"{ReportText.Pari(sbor.Net)} чисти продажби"),
            koloni,
            danni.Items,
            sbor), null);
    }
}
