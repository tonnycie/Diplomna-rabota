using Microsoft.EntityFrameworkCore;
using Pero.Application.Common.Interfaces;
using Pero.Application.Common.Models;
using Pero.Domain.Catalog;
using Pero.Domain.Common;
using Pero.Domain.Reports;

namespace Pero.Application.Reports;

/// <summary>
/// „Анализи → Вариации“ (задача „Анализи → четири справки“, 4.1, решение 4).
///
/// Вариация е продукт, член на група (Р221); групите се четат към днес.
/// **Сметката е на „Продукти“** (`ProductSalesTable` над `ReportOrderLines`) —
/// тук е само кои продукти влизат: членовете на групи, а от тях избраните,
/// групата на един модел или търсените. Продукт извън група не излиза; избор,
/// от който не остава нито една вариация, е празен, не „всички“.
///
/// Заявките: редовете, данните на продуктите, дървото на категориите, а при
/// „Един модел“ — членовете на групата; при линиите — имената.
/// </summary>
public class VariationReportService : IVariationReportService
{
    private readonly IPeroDbContext _context;
    private readonly IDateTime _chasovnik;

    public VariationReportService(IPeroDbContext context, IDateTime chasovnik)
    {
        _context = context;
        _chasovnik = chasovnik;
    }

    public async Task<Result<VariationReportSummary>> SummaryAsync(
        VariationReportQuery query,
        CancellationToken cancellationToken = default)
    {
        var izbor = await IzborAsync(query, cancellationToken);

        if (izbor.Greshka is { } greshka)
        {
            return Result<VariationReportSummary>.Failure(greshka.Code, greshka.Text);
        }

        var period = izbor.Selection.Period;
        var redove = await RedoveAsync(izbor, sasSravnenie: true, cancellationToken);
        var vPerioda = redove.Where(red => red.VPerioda).ToList();
        var vSravnenieto = redove.Where(red => red.VSravnenieto).ToList();
        var grupa = ReportGroups.Izberi(period.Dni, query.Group);

        var seriya = izbor.Izbrani.Count is >= 2 and <= ReportLimits.MaksIzbrani
            ? (await ProductSalesTable.SeriiAsync(_context, period, grupa, izbor.Izbrani, vPerioda, cancellationToken))
                .Select(linia => new ReportSeries(linia.ProductId.ToString(), linia.Name, linia.Items, linia.Net, linia.Orders, linia.Points))
                .ToList()
            : [];

        return Result<VariationReportSummary>.Success(new VariationReportSummary(
            izbor.Selection.Today,
            new ReportRange(period.Ot, period.Do),
            izbor.Selection.Comparison is { } s ? new ReportRange(s.Ot, s.Do) : null,
            grupa,
            ReportGroups.Razresheni(period.Dni),
            ProductSalesTable.Karti(vPerioda, izbor.Selection.Comparison is null ? null : vSravnenieto),
            ProductSalesTable.Tochki(period, grupa, vPerioda),
            izbor.Selection.Comparison is { } zaTochki ? ProductSalesTable.Tochki(zaTochki, grupa, vSravnenieto) : [],
            seriya,
            izbor.Model));
    }

    public async Task<Result<VariationReportPage>> ListAsync(
        VariationReportQuery query,
        CancellationToken cancellationToken = default)
    {
        var tablica = await TablicaAsync(query, cancellationToken);

        if (tablica.Greshka is { } greshka)
        {
            return Result<VariationReportPage>.Failure(greshka.Code, greshka.Text);
        }

        return Result<VariationReportPage>.Success(new VariationReportPage(
            ReportTablePage.Stranica(tablica.Redove, query.Page, query.PageSize),
            tablica.Redove.Count,
            query.Page,
            query.PageSize,
            tablica.Sbor));
    }

    public async Task<Result<VariationReportAll>> AllAsync(
        VariationReportQuery query,
        CancellationToken cancellationToken = default)
    {
        var tablica = await TablicaAsync(query, cancellationToken);

        if (tablica.Greshka is { } greshka)
        {
            return Result<VariationReportAll>.Failure(greshka.Code, greshka.Text);
        }

        return Result<VariationReportAll>.Success(new VariationReportAll(
            new ReportRange(tablica.Izbor.Selection.Period.Ot, tablica.Izbor.Selection.Period.Do),
            tablica.Redove,
            tablica.Sbor,
            tablica.Izbor.Izbrani.Count,
            tablica.Izbor.Model,
            tablica.Izbor.Tarsene));
    }

    // --- Изборът ---------------------------------------------------------------------

    /// <param name="Filtar">Кои редове влизат: подзаявка от членовете на групи.</param>
    /// <param name="Izbrani">Изрично избраните, които са членове — излизат и с нули.</param>
    /// <param name="Izrichni">Избраните или групата на модела, без кошчето.</param>
    /// <param name="Model">Името на продукта от `modelOf`.</param>
    private sealed record Izbor(
        ReportSelection Selection,
        ReportLineFilter Filtar,
        IReadOnlyList<Guid> Izbrani,
        IReadOnlyList<Guid> Izrichni,
        string? Model,
        string? Tarsene,
        ReportError? Greshka);

    private async Task<Izbor> IzborAsync(VariationReportQuery query, CancellationToken cancellationToken)
    {
        var selection = await ReportSelection.ResolveAsync(
            _context,
            query.Preset,
            query.From,
            query.To,
            query.Compare,
            ShopTime.DateOf(_chasovnik.Now),
            cancellationToken);
        var idta = (query.ProductIds ?? []).Distinct().ToList();

        Izbor Otkaz(ReportError greshka) =>
            new(selection, ReportLineFilter.Vsichki, [], [], null, null, greshka);

        if (selection.Error is { } greshka)
        {
            return Otkaz(greshka);
        }

        if (idta.Count > ReportLimits.MaksIzbrani)
        {
            return Otkaz(new ReportError("report.too_many_products", $"Сравняват се до {ReportLimits.MaksIzbrani} вариации."));
        }

        var chlenove = _context.VariantGroupMembers.AsNoTracking();

        // 1. Избраните: само онези, които са в група (Р221).
        if (idta.Count > 0)
        {
            var izbrani = await chlenove
                .Where(chlen => idta.Contains(chlen.ProductId))
                .Select(chlen => chlen.ProductId)
                .ToListAsync(cancellationToken);
            var poReda = idta.Where(izbrani.Contains).ToList();

            return new Izbor(selection, ReportLineFilter.Produkti(poReda), poReda, poReda, null, null, null);
        }

        // 2. „Един модел“: цялата група на продукта. Член в кошчето излиза само
        //    с продажби — редовете му ги има, но изрично не се показва.
        if (query.ModelOf is { } model)
        {
            var grupata = chlenove.Where(chlen => chlenove.Any(negov =>
                negov.ProductId == model && negov.VariantGroupId == chlen.VariantGroupId));

            var chlenoveNaGrupata = await grupata
                .OrderBy(chlen => chlen.SortOrder)
                .Select(chlen => new { chlen.ProductId, chlen.Product!.Name, chlen.Product.Status })
                .ToListAsync(cancellationToken);

            return new Izbor(
                selection,
                ReportLineFilter.Produkti(chlenoveNaGrupata.Select(chlen => chlen.ProductId).ToList()),
                [],
                chlenoveNaGrupata.Where(chlen => chlen.Status != ProductStatus.Trashed).Select(chlen => chlen.ProductId).ToList(),
                chlenoveNaGrupata.FirstOrDefault(chlen => chlen.ProductId == model)?.Name,
                null,
                null);
        }

        // 3. Търсенето: сред членовете, без кошчето — като попъпа.
        if (!string.IsNullOrWhiteSpace(query.Q))
        {
            var tarsene = query.Q.Trim();
            var shablon = $"%{tarsene}%";
            var tarseni = _context.Products
                .Where(produkt => produkt.Status != ProductStatus.Trashed)
                .Where(produkt => chlenove.Any(chlen => chlen.ProductId == produkt.Id))
                .Where(produkt =>
                    EF.Functions.Like(produkt.Name, shablon)
                    || EF.Functions.Like(produkt.Slug, shablon)
                    || produkt.Variants.Any(variant => variant.Sku != null && EF.Functions.Like(variant.Sku, shablon)))
                .Select(produkt => produkt.Id);

            return new Izbor(selection, ReportLineFilter.OtPodzayavka(tarseni), [], [], null, tarsene, null);
        }

        // 4. Всички вариации: членовете на групи с продажби.
        return new Izbor(
            selection,
            ReportLineFilter.OtPodzayavka(chlenove.Select(chlen => chlen.ProductId)),
            [],
            [],
            null,
            null,
            null);
    }

    private Task<List<ReportOrderLine>> RedoveAsync(Izbor izbor, bool sasSravnenie, CancellationToken cancellationToken) =>
        ReportOrderLines.ProchetiAsync(
            _context,
            izbor.Selection.Period,
            sasSravnenie ? izbor.Selection.Comparison : null,
            izbor.Filtar,
            porachkite: null,
            cancellationToken);

    // --- Таблицата ---------------------------------------------------------------------

    private sealed record Tablica(
        Izbor Izbor,
        List<VariationReportRow> Redove,
        VariationReportTotals Sbor,
        ReportError? Greshka);

    private async Task<Tablica> TablicaAsync(VariationReportQuery query, CancellationToken cancellationToken)
    {
        var izbor = await IzborAsync(query, cancellationToken);
        var prazno = new VariationReportTotals(0, 0, 0m, 0);

        if (izbor.Greshka is { } greshka)
        {
            return new Tablica(izbor, [], prazno, greshka);
        }

        var (pole, nepoznato) = ReportTablePage.Pole(query.Sort, ProductReportSortFields.Items, VariationReportSortFields.Vsichki);

        if (nepoznato is not null)
        {
            return new Tablica(izbor, [], prazno, nepoznato);
        }

        var redove = await RedoveAsync(izbor, sasSravnenie: false, cancellationToken);
        var tablica = await ProductSalesTable.RedoveAsync(_context, redove, izbor.Izrichni, cancellationToken);

        // Редовете са на членове: филтърът ги е пуснал, а изричните са членове.
        // Ред на продукт, който междувременно е махнат от групата, не излиза.
        var podredeni = ProductSalesTable.Podredi(tablica.Where(red => red.EChlen).ToList(), pole, query.Desc)
            .Select(red => new VariationReportRow(
                red.Red.ProductId!.Value,
                red.Red.Name,
                red.Red.Sku,
                red.Red.ImageMediaAssetId,
                red.Red.InTrash,
                red.Red.Items,
                red.Red.Net,
                red.Red.Orders,
                red.Red.Variations,
                red.Sastoyanie,
                red.Red.Stock,
                red.Red.TracksStock))
            .ToList();

        var sbor = ProductSalesTable.Sbor(podredeni.Count, redove);

        return new Tablica(izbor, podredeni, new VariationReportTotals(sbor.Products, sbor.Items, sbor.Net, sbor.Orders), null);
    }
}
