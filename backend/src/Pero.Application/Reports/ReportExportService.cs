using System.Text;
using Pero.Application.Common.Interfaces;
using Pero.Application.Common.Models;
using Pero.Domain.Audit;
using Pero.Domain.Reports;

namespace Pero.Application.Reports;

/// <summary>
/// Изтеглянето на справка (задача „Анализи → Приходи“, Етап 4).
///
/// **Едно описание, три писача.** Всяка справка описва колоните си ТУК, на
/// едно място: ключ, заглавие, вид и стойност. От тях и редовете се сглобява
/// обща таблица (`ReportTable`), която получават Excel, CSV и PDF — те не
/// знаят коя е справката. Следващото тапче описва колони и нищо друго.
///
/// **Сборът не се събира наново.** Редът „Общо“ е сборът на сървърната
/// справка — същият като на картите и сборния ред.
///
/// **Винаги всички редове** за периода и филтъра, в подредбата на екрана, не
/// само видимата страница.
/// </summary>
public partial class ReportExportService : IReportExportService
{
    private readonly IRevenueReportService _prihodi;
    private readonly IProductReportService _produkti;
    private readonly IAuditLog _dnevnik;
    private readonly IPeroDbContext _context;
    private readonly IDateTime _chasovnik;
    private readonly IOrderReportService _porachki;
    private readonly IVariationReportService _variacii;
    private readonly ICategoryReportService _kategorii;
    private readonly ICouponReportService _kodove;

    public ReportExportService(
        IRevenueReportService prihodi,
        IProductReportService produkti,
        IAuditLog dnevnik,
        IPeroDbContext context,
        IDateTime chasovnik,
        IOrderReportService porachki,
        IVariationReportService variacii,
        ICategoryReportService kategorii,
        ICouponReportService kodove)
    {
        _prihodi = prihodi;
        _produkti = produkti;
        _dnevnik = dnevnik;
        _context = context;
        _chasovnik = chasovnik;
        _porachki = porachki;
        _variacii = variacii;
        _kategorii = kategorii;
        _kodove = kodove;
    }

    // --- Приходи ----------------------------------------------------------------

    /// <summary>Колоните на „Приходи“ в реда на екрана; първата зависи от групирането.</summary>
    public static IReadOnlyList<ReportColumn<RevenuePointDto, RevenueTotals>> KoloniNaPrihodite(string grupa) =>
    [
        new(
            "date",
            ReportText.ZaglavieNaKofata(grupa),
            ReportColumnKind.Date,
            tochka => grupa == ReportGrouping.Den
                ? tochka.Start
                : ReportText.Kofa(grupa, tochka.Start, tochka.End, tochka.Hour),
            sbor => $"Общо: {ReportText.BroyKofi(grupa, sbor.Rows)}"),
        new("orders", "Поръчки", ReportColumnKind.Integer, tochka => tochka.Orders, sbor => sbor.Orders),
        new("gross", "Брутни продажби (без ДДС)", ReportColumnKind.Money, tochka => tochka.Gross, sbor => sbor.Gross),
        new("returns", "Върнати (без ДДС)", ReportColumnKind.Money, tochka => tochka.Returns, sbor => sbor.Returns),
        new("coupons", "Отстъпки от купони (без ДДС)", ReportColumnKind.Money, tochka => tochka.Coupons, sbor => sbor.Coupons),
        new("net", "Чисти продажби (без ДДС)", ReportColumnKind.Money, tochka => tochka.Net, sbor => sbor.Net),
        new("vat", "ДДС", ReportColumnKind.Money, tochka => tochka.Vat, sbor => sbor.Vat),
        new("shipping", "Доставка (без ДДС)", ReportColumnKind.Money, tochka => tochka.Shipping, sbor => sbor.Shipping),
        new("total", "Общо продажби (с ДДС)", ReportColumnKind.Money, tochka => tochka.Total, sbor => sbor.Total),
    ];

    public async Task<Result<ReportFile>> RevenueAsync(
        RevenueExportRequest request,
        CancellationToken cancellationToken = default)
    {
        if (ProveriFormata(request.Format) is { } greshkaVFormata)
        {
            return greshkaVFormata;
        }

        var pole = string.IsNullOrWhiteSpace(request.Sort) ? RevenueReportSortFields.Date : request.Sort;

        if (!RevenueReportSortFields.Vsichki.Contains(pole, StringComparer.Ordinal))
        {
            return Result<ReportFile>.Failure(
                "report.unknown_sort",
                "По това поле не се подрежда: " + string.Join(" · ", RevenueReportSortFields.Vsichki));
        }

        // Видът на реда е избраният в прозореца, не този на графиката (Р276);
        // сравнението не се чете — във файла го няма.
        var spravka = await _prihodi.AllAsync(
            new RevenueReportQuery
            {
                Preset = request.Preset,
                From = request.From,
                To = request.To,
                Compare = request.Compare,
                Group = request.Group,
            },
            cancellationToken);

        if (!spravka.Succeeded)
        {
            return Result<ReportFile>.Failure(spravka.Code!, spravka.Error!);
        }

        var danni = spravka.Value!;
        var (tablica, nepoznata) = TablicaNaPrihodite(danni, request.Columns, pole, request.Desc);

        if (nepoznata is not null)
        {
            return NepoznataKolona(nepoznata);
        }

        return await ZapishiAsync("prihodi", request.Format!, danni.Period, tablica!, danni.Group, cancellationToken);
    }

    /// <summary>
    /// Наставката на името по вида на реда (Р279): по дни името е старото, иначе
    /// три файла за един период биха били с едно и също име.
    /// </summary>
    public static string NaslavkaNaImeto(string grupa) => grupa switch
    {
        ReportGroups.Chas => "-po-chasove",
        ReportGrouping.Sedmica => "-po-sedmici",
        ReportGrouping.Mesec => "-po-meseci",
        _ => string.Empty,
    };

    /// <summary>
    /// Таблицата на файла от вече прочетените редове — чиста функция: същата
    /// таблица дава и PDF-а, и изображенията, с които той се гледа на око.
    /// </summary>
    /// <returns>Таблицата или непознатия ключ на колона.</returns>
    public static (ReportTable? Tablica, string? Nepoznata) TablicaNaPrihodite(
        RevenueReportAll danni,
        IReadOnlyList<string>? kolonite,
        string pole,
        bool nizhodyashto)
    {
        var (koloni, nepoznata) = ReportTables.Izberi(KoloniNaPrihodite(danni.Group), kolonite);

        if (nepoznata is not null)
        {
            return (null, nepoznata);
        }

        var sbor = danni.Totals;

        return (ReportTables.Sglobi(
            "Приходи",
            ReportText.Obhvat(danni.Period.From, danni.Period.To),
            [],
            string.Join(" · ",
                ReportText.BroyKofi(danni.Group, sbor.Rows),
                ReportText.Broy(sbor.Orders, "поръчка", "поръчки"),
                $"{ReportText.Pari(sbor.Gross)} брутни",
                $"{ReportText.Pari(sbor.Returns)} върнати",
                $"{ReportText.Pari(sbor.Coupons)} отстъпки",
                $"{ReportText.Pari(sbor.Net)} чисти",
                $"{ReportText.Pari(sbor.Vat)} ДДС",
                $"{ReportText.Pari(sbor.Shipping)} доставка",
                $"{ReportText.Pari(sbor.Total)} общо"),
            koloni,
            RevenueReportSortFields.Podredi(danni.Points, pole, nizhodyashto),
            sbor), null);
    }

    // --- Продукти ---------------------------------------------------------------

    /// <summary>Колоните на „Продукти“ в реда на екрана.</summary>
    public static IReadOnlyList<ReportColumn<ProductReportRow, ProductReportTotals>> KoloniNaProduktite() =>
    [
        new(
            "name",
            "Заглавие на продукта",
            ReportColumnKind.Text,
            red => red.Name,
            sbor => $"Общо: {ReportText.Broy(sbor.Products, "продукт", "продукта")}"),
        new("sku", "Код", ReportColumnKind.Text, red => red.Sku ?? string.Empty, _ => string.Empty),
        new("items", "Разпродадени продукти", ReportColumnKind.Integer, red => red.Items, sbor => sbor.Items),
        new("net", "Чисти продажби (без ДДС)", ReportColumnKind.Money, red => red.Net, sbor => sbor.Net),
        new("orders", "Поръчки", ReportColumnKind.Integer, red => red.Orders, sbor => sbor.Orders),
        new(
            "categories",
            "Категории",
            ReportColumnKind.Text,
            red => string.Join(" | ", red.Categories.Select(kategoriya => string.Join(" › ", kategoriya.Path))),
            _ => string.Empty),

        // Изтритият продукт е с празни „Вариации“ и „Наличност“; продукт, който
        // не следи бройките, е „Не се следи“ — текст в числовата колона.
        new("variations", "Вариации", ReportColumnKind.Integer, red => red.Exists ? red.Variations : string.Empty, _ => string.Empty),
        new(
            "stock",
            "Наличност",
            ReportColumnKind.Integer,
            red => !red.Exists ? string.Empty : red.TracksStock ? red.Stock : "Не се следи",
            _ => string.Empty),
    ];

    /// <summary>„Продукти“ минава по общия път на справките със страници (`IzteglyaneAsync`).</summary>
    public Task<Result<ReportFile>> ProductsAsync(
        ProductReportExportRequest request,
        CancellationToken cancellationToken = default) =>
        IzteglyaneAsync(
            "produkti",
            request.Format,
            () => _produkti.AllAsync(
                new ProductReportQuery
                {
                    Preset = request.Preset,
                    From = request.From,
                    To = request.To,
                    Compare = request.Compare,
                    ProductIds = request.ProductIds,
                    Q = request.Q,
                    Sort = request.Sort,
                    Desc = request.Desc,
                },
                cancellationToken),
            danni => (danni.Period, TablicaNaProduktite(danni, request.Columns)),
            cancellationToken);

    /// <summary>Таблицата на файла от вече прочетените редове — чиста функция, както при „Приходи“.</summary>
    public static (ReportTable? Tablica, string? Nepoznata) TablicaNaProduktite(
        ProductReportAll danni,
        IReadOnlyList<string>? kolonite)
    {
        var (koloni, nepoznata) = ReportTables.Izberi(KoloniNaProduktite(), kolonite);

        if (nepoznata is not null)
        {
            return (null, nepoznata);
        }

        // Филтърът се казва под периода: иначе разпечатката изглежда като за
        // целия магазин.
        IReadOnlyList<string> belezhki = danni.SelectedProducts > 0
            ? [$"Избрани продукти: {danni.SelectedProducts}"]
            : danni.Search is { } tarsene
                ? [$"Търсене: „{tarsene}“"]
                : [];

        var sbor = danni.Totals;

        return (ReportTables.Sglobi(
            "Продукти",
            ReportText.Obhvat(danni.Period.From, danni.Period.To),
            belezhki,
            string.Join(" · ",
                ReportText.Broy(sbor.Products, "продукт", "продукта"),
                ReportText.Broy(sbor.Items, "бройка", "бройки"),
                $"{ReportText.Pari(sbor.Net)} чисти продажби",
                ReportText.Broy(sbor.Orders, "поръчка", "поръчки")),
            koloni,
            danni.Items,
            sbor), null);
    }

    // --- Общото -------------------------------------------------------------------

    private static Result<ReportFile>? ProveriFormata(string? format) =>
        format is not null && ReportExportFormats.Vsichki.Contains(format, StringComparer.Ordinal)
            ? null
            : Result<ReportFile>.Failure(
                "report.unknown_format",
                "Непознат формат. Възможните са „xlsx“, „csv“ и „pdf“.");

    private static Result<ReportFile> NepoznataKolona(string klyuch) =>
        Result<ReportFile>.Failure("report.unknown_column", $"Непозната колона „{klyuch}“.");

    /// <summary>
    /// Пише файла и реда в дневника. Редът се пише само при успех — дневникът не
    /// твърди неща, които не са станали.
    /// </summary>
    /// <param name="grupa">Видът на реда — само за „Приходи“: в името и в дневника.</param>
    private async Task<Result<ReportFile>> ZapishiAsync(
        string spravka,
        string format,
        ReportRange period,
        ReportTable tablica,
        string? grupa,
        CancellationToken cancellationToken)
    {
        // Границата е по редовете на файла, тоест по избрания вид ред.
        if (format == ReportExportFormats.Pdf && !ReportPdfLimit.Pozvolen(tablica.Redove.Count))
        {
            return Result<ReportFile>.Failure(
                "report.pdf_too_long",
                $"PDF се прави до {ReportPdfLimit.MaksRedove} реда. Избери Excel или по-кратък период.");
        }

        var naslavka = grupa is null ? string.Empty : NaslavkaNaImeto(grupa);
        var ime = $"analizi-{spravka}-{CsvWriter.Data(period.From)}-{CsvWriter.Data(period.To)}{naslavka}.{format}";

        var (sadarzhanie, vid) = format switch
        {
            ReportExportFormats.Xlsx => (XlsxWriter.Sglobi(tablica), XlsxWriter.ContentType),
            ReportExportFormats.Pdf => (ReportPdfDocument.Generiray(tablica, _chasovnik.Now), "application/pdf"),
            _ => (Encoding.UTF8.GetBytes(CsvWriter.Sglobi(tablica)), CsvDialect.ExcelBg.ContentType),
        };

        var koloni = tablica.Koloni.Select(kolona => kolona.Klyuch).ToList();
        var obhvat = new { ot = CsvWriter.Data(period.From), @do = CsvWriter.Data(period.To) };

        // „Продукти“ няма вид на реда: редът в дневника ѝ е както досега.
        object promeni = grupa is null
            ? new { spravka, format, koloni, period = obhvat, redove = tablica.Redove.Count, fayl = ime }
            : new { spravka, format, grupa, koloni, period = obhvat, redove = tablica.Redove.Count, fayl = ime };

        _dnevnik.Add(
            AuditActions.ReportExported,
            entityType: "report",
            entityId: spravka,
            changes: promeni);

        await _context.SaveChangesAsync(cancellationToken);

        return Result<ReportFile>.Success(new ReportFile(sadarzhanie, vid, ime, tablica.Redove.Count));
    }
}
