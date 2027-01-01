using Microsoft.EntityFrameworkCore;
using Pero.Application.Common.Interfaces;
using Pero.Application.Common.Models;
using Pero.Domain.Catalog;
using Pero.Domain.Common;
using Pero.Domain.Reports;

namespace Pero.Application.Reports;

/// <summary>
/// „Анализи → Продукти“ (задача „Анализи“, Етап 2).
///
/// **Всяко число е сбор от закръглени редове.** Редовете на поръчките се
/// четат наведнъж, отстъпката на всяка поръчка се разпределя по ВСИЧКИТЕ ѝ
/// редове (`NetLines`) и чак после се филтрира по продукт. Обратният ред би
/// стоварил отстъпката на цялата поръчка върху единствения прочетен ред.
/// Картата, графиката, таблицата, сборният ред и файлът събират същите
/// редове и затова съвпадат до стотинка.
///
/// **Броят SQL заявки е постоянен:** редовете на поръчките (едно четене за
/// периода и сравнението), данните за продуктите в резултата и дървото на
/// категориите. Разпределянето, кофите и подредбата са в паметта.
///
/// Сметката над прочетените редове е обща с „Вариации“ (`ProductSalesTable`);
/// тук са изборът на продуктите и търсенето.
/// </summary>
public class ProductReportService : IProductReportService
{
    private readonly IPeroDbContext _context;
    private readonly IDateTime _chasovnik;

    public ProductReportService(IPeroDbContext context, IDateTime chasovnik)
    {
        _context = context;
        _chasovnik = chasovnik;
    }

    public async Task<Result<ProductReportSummary>> SummaryAsync(
        ProductReportQuery query,
        CancellationToken cancellationToken = default)
    {
        var izbor = await RazreshiAsync(query, cancellationToken);

        if (izbor.Greshka is { } greshka)
        {
            return Result<ProductReportSummary>.Failure(greshka.Kod, greshka.Tekst);
        }

        var redove = await RedoveAsync(izbor, sasSravnenie: true, cancellationToken);
        var vPerioda = redove.Where(red => red.VPerioda).ToList();
        var vSravnenieto = redove.Where(red => red.VSravnenieto).ToList();

        var dni = izbor.Period.Dni;
        var grupa = ReportGroups.Izberi(dni, query.Group);

        var seriya = izbor.ProduktiIdta.Count is >= 2 and <= ProductReportLimits.MaksProdukti
            ? (await ProductSalesTable.SeriiAsync(_context, izbor.Period, grupa, izbor.ProduktiIdta, vPerioda, cancellationToken))
                .Select(linia => new ProductSeries(linia.ProductId, linia.Name, linia.Items, linia.Net, linia.Orders, linia.Points))
                .ToList()
            : [];

        // Без сравнение („От началото“) картите са без процент, а точките му — празни.
        return Result<ProductReportSummary>.Success(new ProductReportSummary(
            izbor.Dnes,
            new ReportRange(izbor.Period.Ot, izbor.Period.Do),
            izbor.Sravnenie is { } sravnenie ? new ReportRange(sravnenie.Ot, sravnenie.Do) : null,
            grupa,
            ReportGroups.Razresheni(dni),
            ProductSalesTable.Karti(vPerioda, izbor.Sravnenie is null ? null : vSravnenieto),
            ProductSalesTable.Tochki(izbor.Period, grupa, vPerioda),
            izbor.Sravnenie is { } zaTochki ? ProductSalesTable.Tochki(zaTochki, grupa, vSravnenieto) : [],
            seriya));
    }

    public async Task<Result<ProductReportPage>> ListAsync(
        ProductReportQuery query,
        CancellationToken cancellationToken = default)
    {
        var tablica = await TablicaAsync(query, cancellationToken);

        if (tablica.Greshka is { } greshka)
        {
            return Result<ProductReportPage>.Failure(greshka.Kod, greshka.Tekst);
        }

        var stranica = tablica.Redove
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToList();

        return Result<ProductReportPage>.Success(new ProductReportPage(
            stranica,
            tablica.Redove.Count,
            query.Page,
            query.PageSize,
            tablica.Sbor));
    }

    public async Task<Result<ProductReportAll>> AllAsync(
        ProductReportQuery query,
        CancellationToken cancellationToken = default)
    {
        var tablica = await TablicaAsync(query, cancellationToken);

        if (tablica.Greshka is { } greshka)
        {
            return Result<ProductReportAll>.Failure(greshka.Kod, greshka.Tekst);
        }

        return Result<ProductReportAll>.Success(new ProductReportAll(
            new ReportRange(tablica.Period.Ot, tablica.Period.Do),
            tablica.Redove,
            tablica.Sbor,
            tablica.IzbraniProdukti,
            tablica.Tarsene));
    }

    // --- Изборът ---------------------------------------------------------------

    private sealed record Greshka(string Kod, string Tekst);

    /// <param name="Sravnenie">`null` при „От началото“.</param>
    private sealed record Izbor(
        DateOnly Dnes,
        string Preset,
        Period Period,
        Period? Sravnenie,
        IReadOnlyList<Guid> ProduktiIdta,
        string? Tarsene,
        Greshka? Greshka);

    /// <summary>
    /// Параметрите към периоди и филтър. Периодът и сравнението са общият
    /// <see cref="ReportSelection"/> — и началото на „От началото“ е общото, с
    /// филтър по продукт или без; тук остава само броят продукти.
    /// </summary>
    private async Task<Izbor> RazreshiAsync(ProductReportQuery query, CancellationToken cancellationToken)
    {
        var izbor = await ReportSelection.ResolveAsync(
            _context,
            query.Preset,
            query.From,
            query.To,
            query.Compare,
            ShopTime.DateOf(_chasovnik.Now),
            cancellationToken);
        var idta = (query.ProductIds ?? []).Distinct().ToList();
        var tarsene = idta.Count == 0 && !string.IsNullOrWhiteSpace(query.Q) ? query.Q.Trim() : null;

        Izbor Otkaz(string kod, string tekst) =>
            new(izbor.Today, izbor.Preset, default, null, idta, tarsene, new Greshka(kod, tekst));

        if (izbor.Error is { } greshka)
        {
            return Otkaz(greshka.Code, greshka.Text);
        }

        if (idta.Count > ProductReportLimits.MaksProdukti)
        {
            return Otkaz("report.too_many_products", $"Сравняват се до {ProductReportLimits.MaksProdukti} продукта.");
        }

        return new Izbor(
            izbor.Today,
            izbor.Preset,
            izbor.Period,
            izbor.Comparison,
            idta,
            tarsene,
            null);
    }

    // --- Редовете на поръчките ------------------------------------------------

    /// <summary>
    /// ЕДНА заявка: всички редове на броимите поръчки в периода (и в
    /// сравнението), в които има поне един продукт от филтъра. Общото четене
    /// (`ReportOrderLines`) разпределя отстъпката по ВСИЧКИТЕ редове на
    /// поръчката и чак после маха редовете извън филтъра.
    /// </summary>
    private Task<List<ReportOrderLine>> RedoveAsync(
        Izbor izbor,
        bool sasSravnenie,
        CancellationToken cancellationToken)
    {
        // Без сравнение (таблицата, файлът, „От началото“) условието чете само
        // периода и никой ред не носи белег „в сравнението“.
        var filtar = izbor.ProduktiIdta.Count > 0
            ? ReportLineFilter.Produkti(izbor.ProduktiIdta)
            : izbor.Tarsene is not null
                ? ReportLineFilter.OtPodzayavka(Tarseni(izbor.Tarsene))
                : ReportLineFilter.Vsichki;

        return ReportOrderLines.ProchetiAsync(
            _context,
            izbor.Period,
            sasSravnenie ? izbor.Sravnenie : null,
            filtar,
            porachkite: null,
            cancellationToken);
    }

    /// <summary>
    /// Продуктите, които намира попъпът: име, адрес или код, без кошчето.
    /// Подзаявка, не списък с ид-та — търсене „а“ може да хване стотици.
    /// </summary>
    private IQueryable<Guid> Tarseni(string tarsene)
    {
        var shablon = $"%{tarsene}%";

        return _context.Products
            .Where(produkt => produkt.Status != ProductStatus.Trashed)
            .Where(produkt =>
                EF.Functions.Like(produkt.Name, shablon)
                || EF.Functions.Like(produkt.Slug, shablon)
                || produkt.Variants.Any(variant =>
                    variant.Sku != null && EF.Functions.Like(variant.Sku, shablon)))
            .Select(produkt => produkt.Id);
    }

    // --- Таблицата -------------------------------------------------------------

    private sealed record Tablica(
        Period Period,
        List<ProductReportRow> Redove,
        ProductReportTotals Sbor,
        Greshka? Greshka,
        int IzbraniProdukti = 0,
        string? Tarsene = null);

    private async Task<Tablica> TablicaAsync(ProductReportQuery query, CancellationToken cancellationToken)
    {
        var izbor = await RazreshiAsync(query, cancellationToken);
        var prazno = new ProductReportTotals(0, 0, 0m, 0);

        if (izbor.Greshka is { } greshka)
        {
            return new Tablica(default, [], prazno, greshka);
        }

        var pole = string.IsNullOrWhiteSpace(query.Sort) ? ProductReportSortFields.Items : query.Sort;

        if (!ProductReportSortFields.Vsichki.Contains(pole, StringComparer.Ordinal))
        {
            return new Tablica(default, [], prazno, new Greshka(
                "report.unknown_sort",
                "По това поле не се подрежда: " + string.Join(" · ", ProductReportSortFields.Vsichki)));
        }

        var redove = await RedoveAsync(izbor, sasSravnenie: false, cancellationToken);
        var tablica = await ProductSalesTable.RedoveAsync(_context, redove, izbor.ProduktiIdta, cancellationToken);
        var podredeni = ProductSalesTable.Podredi(tablica, pole, query.Desc).Select(red => red.Red).ToList();

        return new Tablica(
            izbor.Period,
            podredeni,
            ProductSalesTable.Sbor(podredeni.Count, redove),
            null,
            izbor.ProduktiIdta.Count,
            izbor.Tarsene);
    }
}
