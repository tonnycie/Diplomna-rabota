using Pero.Domain.Reports;

namespace Pero.Application.Reports;

/// <summary>Файлът на „Анализи → Кодове за отстъпка“ (задача „Анализи → четири справки“, Етап 5).</summary>
public static class CouponReportExport
{
    /// <summary>„1–31 дек. 2024 (изтекъл)“; валиден код е без дума; без запис на купона — празно.</summary>
    public static string ValidnostVTekst(CouponReportRow red)
    {
        if (red.State is not { } sastoyanie)
        {
            return string.Empty;
        }

        var validnost = CouponReport.Validnost(red.ValidFrom, red.ValidTo);
        var duma = CouponReport.TekstNaSastoyanieto(sastoyanie);

        return duma.Length == 0 ? validnost : $"{validnost} ({duma})";
    }

    /// <summary>Колоните в реда на екрана; кодът е винаги във файла.</summary>
    public static IReadOnlyList<ReportColumn<CouponReportRow, CouponReportTotals>> Koloni() =>
    [
        new("code", "Код", ReportColumnKind.Text, red => red.Code, sbor => $"Общо: {ReportText.Broy(sbor.Coupons, "код", "кода")}"),
        new("orders", "Поръчки", ReportColumnKind.Integer, red => red.Orders, sbor => sbor.Orders),
        new("returned", "Върнати", ReportColumnKind.Integer, red => red.Returned, sbor => sbor.Returned),
        new("amount", "Намаление (без ДДС)", ReportColumnKind.Money, red => red.Amount, sbor => sbor.Amount),
        new("validity", "Валидност", ReportColumnKind.Text, ValidnostVTekst, _ => string.Empty),
        new(
            "kind",
            "Вид",
            ReportColumnKind.Text,
            red => red.Kind is { } vid && red.Value is { } stoynost ? CouponReport.Vid(vid, stoynost) : string.Empty,
            _ => string.Empty),
    ];

    public static (ReportTable? Tablica, string? Nepoznata) Tablica(CouponReportAll danni, IReadOnlyList<string>? kolonite)
    {
        var (koloni, nepoznata) = ReportTables.Izberi(Koloni(), kolonite);

        if (nepoznata is not null)
        {
            return (null, nepoznata);
        }

        IReadOnlyList<string> belezhki = danni.SelectedCoupons > 0
            ? [$"Избрани кодове: {danni.SelectedCoupons}"]
            : danni.Search is { } tarsene
                ? [$"Търсене: „{tarsene}“"]
                : [];

        var sbor = danni.Totals;

        return (ReportTables.Sglobi(
            "Кодове за отстъпка",
            ReportText.Obhvat(danni.Period.From, danni.Period.To),
            belezhki,
            string.Join(" · ",
                ReportText.Broy(sbor.Coupons, "код", "кода"),
                ReportText.Broy(sbor.Orders, "поръчка", "поръчки"),
                ReportText.Broy(sbor.Returned, "върната", "върнати"),
                $"{ReportText.Pari(sbor.Amount)} намаление"),
            koloni,
            danni.Items,
            sbor), null);
    }
}
