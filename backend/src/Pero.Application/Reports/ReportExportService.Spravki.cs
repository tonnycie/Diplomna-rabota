using Pero.Application.Common.Models;
using Pero.Domain.Reports;

namespace Pero.Application.Reports;

/// <summary>
/// Изтеглянията на „Поръчки“, „Вариации“, „Категории“ и „Кодове за отстъпка“
/// (задача „Анализи → четири справки“, Етап 5) — отделен файл, за да не расте
/// общият. Колоните им са описани в `OrderReportExport`, `VariationReportExport`,
/// `CategoryReportExport` и `CouponReportExport`; тук е само пътят до файла.
/// </summary>
public partial class ReportExportService
{
    public Task<Result<ReportFile>> OrdersAsync(OrderReportExportRequest request, CancellationToken cancellationToken = default) =>
        IzteglyaneAsync(
            "porachki",
            request.Format,
            () => _porachki.AllAsync(
                new OrderReportQuery
                {
                    Preset = request.Preset, From = request.From, To = request.To, Compare = request.Compare,
                    Show = request.Show, Sort = request.Sort, Desc = request.Desc,
                },
                cancellationToken),
            danni => (danni.Period, OrderReportExport.Tablica(danni, request.Columns)),
            cancellationToken);

    public Task<Result<ReportFile>> VariationsAsync(VariationReportExportRequest request, CancellationToken cancellationToken = default) =>
        IzteglyaneAsync(
            "variacii",
            request.Format,
            () => _variacii.AllAsync(
                new VariationReportQuery
                {
                    Preset = request.Preset, From = request.From, To = request.To, Compare = request.Compare,
                    ProductIds = request.ProductIds, ModelOf = request.ModelOf, Q = request.Q, Sort = request.Sort, Desc = request.Desc,
                },
                cancellationToken),
            danni => (danni.Period, VariationReportExport.Tablica(danni, request.Columns)),
            cancellationToken);

    public Task<Result<ReportFile>> CategoriesAsync(CategoryReportExportRequest request, CancellationToken cancellationToken = default) =>
        IzteglyaneAsync(
            "kategorii",
            request.Format,
            () => _kategorii.AllAsync(
                new CategoryReportQuery
                {
                    Preset = request.Preset, From = request.From, To = request.To, Compare = request.Compare,
                    CategoryIds = request.CategoryIds, Q = request.Q, Sort = request.Sort, Desc = request.Desc,
                },
                cancellationToken),
            danni => (danni.Period, CategoryReportExport.Tablica(danni, request.Columns)),
            cancellationToken);

    public Task<Result<ReportFile>> CouponsAsync(CouponReportExportRequest request, CancellationToken cancellationToken = default) =>
        IzteglyaneAsync(
            "kodove",
            request.Format,
            () => _kodove.AllAsync(
                new CouponReportQuery
                {
                    Preset = request.Preset, From = request.From, To = request.To, Compare = request.Compare,
                    Keys = request.Keys, Q = request.Q, Sort = request.Sort, Desc = request.Desc,
                },
                cancellationToken),
            danni => (danni.Period, CouponReportExport.Tablica(danni, request.Columns)),
            cancellationToken);

    /// <summary>
    /// Общият път на файла за справка със страници: форматът, всички редове
    /// от услугата (тя проверява периода, филтъра и подредбата), таблицата,
    /// записът с дневника и границата на PDF.
    /// </summary>
    private async Task<Result<ReportFile>> IzteglyaneAsync<TVsichki>(
        string spravka,
        string? format,
        Func<Task<Result<TVsichki>>> vsichki,
        Func<TVsichki, (ReportRange Period, (ReportTable? Tablica, string? Nepoznata) Tablica)> tablicata,
        CancellationToken cancellationToken)
    {
        if (ProveriFormata(format) is { } greshkaVFormata)
        {
            return greshkaVFormata;
        }

        var rezultat = await vsichki();

        if (!rezultat.Succeeded)
        {
            return Result<ReportFile>.Failure(rezultat.Code!, rezultat.Error!);
        }

        var (period, (tablica, nepoznata)) = tablicata(rezultat.Value!);

        return nepoznata is not null
            ? NepoznataKolona(nepoznata)
            : await ZapishiAsync(spravka, format!, period, tablica!, grupa: null, cancellationToken);
    }
}
