using Microsoft.EntityFrameworkCore;
using Pero.Application.Common.Interfaces;
using Pero.Application.Common.Models;
using Pero.Domain.Audit;
using Pero.Domain.Common;
using Pero.Domain.Orders;
using Pero.Domain.Reports;
using Pero.Domain.Taxes;

namespace Pero.Application.Reports;

/// <summary>
/// „Анализи → Печалба“ (задача „… данъци и „Печалба““, Етап 8, Р325–Р330).
///
/// **Чете поръчките на „Приходи“** (`ReportRevenueOrders`): чистото и доставката
/// са същите числа, а доставната цена, бройките и куриерът са колони в същата
/// заявка. Кофите, картите, сборът и файлът са сбор от едни и същи точки, затова
/// не могат да се разминат.
///
/// **Данъкът е за целия период, по календарни години** (Р328): не е сбор от
/// редовете и няма стойност по дни — той е в сметката, не в таблицата.
/// </summary>
public class ProfitReportService : IProfitReportService
{
    /// <summary>Колко имена на продукти без доставна цена носи отговорът.</summary>
    public const int MaksImenaBezCena = 20;

    private readonly IPeroDbContext _context;
    private readonly IDateTime _chasovnik;
    private readonly IAuditLog _dnevnik;
    private readonly ICurrentUser _tekusht;

    public ProfitReportService(IPeroDbContext context, IDateTime chasovnik, IAuditLog dnevnik, ICurrentUser tekusht)
    {
        _context = context;
        _chasovnik = chasovnik;
        _dnevnik = dnevnik;
        _tekusht = tekusht;
    }

    public async Task<Result<ProfitReportSummary>> SummaryAsync(
        ProfitReportQuery query,
        CancellationToken cancellationToken = default)
    {
        var izbor = await IzborAsync(query, cancellationToken);

        if (izbor.Error is { } greshka)
        {
            return Result<ProfitReportSummary>.Failure(greshka.Code, greshka.Text);
        }

        var porachki = await ReportRevenueOrders.ProchetiAsync(
            _context, izbor.Period, izbor.Comparison, porachkite: null, cancellationToken);

        var grupa = ReportGroups.Izberi(izbor.Period.Dni, query.Group);
        var vPerioda = porachki.Where(porachka => porachka.VPerioda).ToList();
        var sega = Smetni(izbor.Period, grupa, vPerioda);

        Smetka? predi = izbor.Comparison is { } sravnenie
            ? Smetni(sravnenie, grupa, porachki.Where(porachka => porachka.VSravnenieto))
            : null;

        var zapisi = await _context.TaxYears
            .AsNoTracking()
            .Select(red => new TaxYearRates(red.Year, red.LegalForm, red.ProfitRate, red.DividendRate, false))
            .ToListAsync(cancellationToken);

        var danatsi = ProfitTax.Smetni(vPerioda.Select(porachka => new ProfitLine(porachka.Red.Moment, porachka.Pechalba)), izbor.Period, zapisi);

        return Result<ProfitReportSummary>.Success(new ProfitReportSummary(
            izbor.Today,
            new ReportRange(izbor.Period.Ot, izbor.Period.Do),
            izbor.Comparison is { } s ? new ReportRange(s.Ot, s.Do) : null,
            grupa,
            ReportGroups.Razresheni(izbor.Period.Dni),
            ReportGroups.RazresheniZaFayl(izbor.Period.Dni)
                .Select(vid => new ReportFileGroup(vid, ReportPoints.KolkoKofi(izbor.Period, vid)))
                .ToList(),
            new ProfitCards(
                ReportCard.Of(sega.Sbor.Net, predi?.Sbor.Net),
                ReportCard.Of(sega.Sbor.Shipping, predi?.Sbor.Shipping),
                ReportCard.Of(sega.Sbor.Cost, predi?.Sbor.Cost),
                ReportCard.Of(sega.Sbor.Courier, predi?.Sbor.Courier),
                ReportCard.Of(sega.Sbor.Profit, predi?.Sbor.Profit)),
            sega.Tochki,
            predi?.Tochki ?? [],
            sega.Totals,
            new ProfitTaxes(
                danatsi.Years
                    .Select(red => new ProfitTaxYear(
                        red.Year, red.LegalForm, red.Profit, red.ProfitRate, red.ProfitTax, red.DividendRate, red.DividendTax, red.IsDefault))
                    .ToList(),
                danatsi.ProfitTax,
                danatsi.DividendTax,
                danatsi.Left),
            // „ДДС“ от „Приходи“ — същите точки, само за сведение.
            RevenueSums.Sbor(vPerioda
                .Where(porachka => ShopTime.DateOf(porachka.Red.Moment) is var den && den >= izbor.Period.Ot && den <= izbor.Period.Do)
                .Select(porachka => porachka.Red.Sumi)).Vat,
            Lipsi(izbor.Period, vPerioda, sega.Sbor)));
    }

    public async Task<Result<ProfitReportAll>> AllAsync(
        ProfitReportQuery query,
        CancellationToken cancellationToken = default)
    {
        var izbor = await IzborAsync(query, cancellationToken);

        if (izbor.Error is { } greshka)
        {
            return Result<ProfitReportAll>.Failure(greshka.Code, greshka.Text);
        }

        // Видът на реда за файла — както при „Приходи“ (Р276): празното е като на
        // екрана, непозволеното е отказ.
        var razresheni = ReportGroups.RazresheniZaFayl(izbor.Period.Dni);
        var grupa = string.IsNullOrWhiteSpace(query.Group) ? ReportGroups.Izberi(izbor.Period.Dni, null) : query.Group;

        if (!razresheni.Contains(grupa, StringComparer.Ordinal))
        {
            return Result<ProfitReportAll>.Failure(
                "report.unknown_group",
                $"Непознат вид ред. Възможните за този период са: {string.Join(" · ", razresheni.Select(ReportText.VidRed))}.");
        }

        var porachki = await ReportRevenueOrders.ProchetiAsync(_context, izbor.Period, null, porachkite: null, cancellationToken);
        var smetka = Smetni(izbor.Period, grupa, porachki);

        return Result<ProfitReportAll>.Success(new ProfitReportAll(
            new ReportRange(izbor.Period.Ot, izbor.Period.Do),
            grupa,
            smetka.Tochki,
            smetka.Totals));
    }

    /// <summary>
    /// „Попълни липсващите“: днешната доставна цена и днешната цена на куриера на
    /// метода — САМО в празните полета на старите поръчки, за всички периоди, в една
    /// транзакция. Попълнено число не се сменя никога; ред с изтрит вариант и
    /// поръчка с изтрит метод остават празни. Поръчките са тези на справките
    /// (`RevenueOrders.ZaPrihodi`): отказаните и кошчето не влизат.
    /// </summary>
    public async Task<ProfitFillResult> FillMissingAsync(CancellationToken cancellationToken = default)
    {
        await using var tranzakciya = await _context.BeginTransactionAsync(cancellationToken);

        var porachki = _context.Orders.Where(RevenueOrders.ZaPrihodi);

        var redove = await _context.OrderItems
            .Where(red => red.UnitCost == null
                && porachki.Any(porachka => porachka.Id == red.OrderId)
                && _context.ProductVariants.Any(variant => variant.Id == red.ProductVariantId && variant.CostPrice != null))
            .ExecuteUpdateAsync(
                red => red.SetProperty(
                    pole => pole.UnitCost,
                    pole => _context.ProductVariants
                        .Where(variant => variant.Id == pole.ProductVariantId)
                        .Select(variant => variant.CostPrice)
                        .FirstOrDefault()),
                cancellationToken);

        var sKurier = await porachki
            .Where(porachka => porachka.CourierCost == null
                && _context.ShippingMethods.Any(metod => metod.Id == porachka.ShippingMethodId && metod.CourierCost != null))
            .ExecuteUpdateAsync(
                porachka => porachka.SetProperty(
                    pole => pole.CourierCost,
                    pole => _context.ShippingMethods
                        .Where(metod => metod.Id == pole.ShippingMethodId)
                        .Select(metod => metod.CourierCost)
                        .FirstOrDefault()),
                cancellationToken);

        // Броят, без числата (Р330).
        _dnevnik.Add(
            AuditActions.ReportCostsFilled,
            "report",
            "pechalba",
            new { redove, porachki = sKurier },
            _tekusht.UserId,
            _tekusht.Email);

        await _context.SaveChangesAsync(cancellationToken);
        await tranzakciya.CommitAsync(cancellationToken);

        return new ProfitFillResult(redove, sKurier);
    }

    // --- Помощници ---------------------------------------------------------------

    private Task<ReportSelection> IzborAsync(ProfitReportQuery query, CancellationToken cancellationToken) =>
        ReportSelection.ResolveAsync(
            _context,
            query.Preset,
            query.From,
            query.To,
            query.Compare,
            ShopTime.DateOf(_chasovnik.Now),
            cancellationToken);

    private sealed record Smetka(IReadOnlyList<ProfitPointDto> Tochki, ProfitSums Sbor, ProfitTotals Totals);

    /// <summary>Кофите и сборът им — сборът е от ТОЧКИТЕ, както в „Приходи“.</summary>
    private static Smetka Smetni(Period period, string grupa, IEnumerable<ReportRevenueOrder> porachki)
    {
        var tochki = ProfitPoints.Postroy(period, grupa, porachki.Select(porachka => new ProfitLine(porachka.Red.Moment, porachka.Pechalba)));
        var sbor = ProfitSums.Sbor(tochki.Select(tochka => tochka.Sumi));

        return new Smetka(
            tochki.Select(tochka => new ProfitPointDto(
                tochka.Nachalo,
                tochka.Kray,
                tochka.Chas,
                tochka.Sumi.Orders,
                tochka.Sumi.Net,
                tochka.Sumi.NetWithoutCost,
                tochka.Sumi.Shipping,
                tochka.Sumi.Cost,
                tochka.Sumi.Courier,
                tochka.Sumi.Profit)).ToList(),
            sbor,
            new ProfitTotals(tochki.Count, sbor.Orders, sbor.Net, sbor.NetWithoutCost, sbor.Shipping, sbor.Cost, sbor.Courier, sbor.Profit));
    }

    /// <summary>
    /// Продажбите без доставна цена и поръчките без куриер в периода. Числата са от
    /// сбора на точките — същите като в сметката; имената — от редовете.
    /// </summary>
    private static ProfitMissing Lipsi(Period period, IEnumerable<ReportRevenueOrder> porachki, ProfitSums sbor)
    {
        var produkti = porachki
            .Where(porachka => ShopTime.DateOf(porachka.Red.Moment) is var den && den >= period.Ot && den <= period.Do)
            .SelectMany(porachka => porachka.BezDostavnaCena ?? [])
            .GroupBy(red => red.ProductId is { } id ? id.ToString() : $"ime:{red.Name}")
            .Select(grupa => new ProfitMissingProduct(grupa.First().ProductId, grupa.First().Name))
            .OrderBy(red => red.Name, StringComparer.CurrentCulture)
            .ToList();

        return new ProfitMissing(
            sbor.LinesWithoutCost,
            sbor.NetWithoutCost,
            produkti.Count,
            produkti.Take(MaksImenaBezCena).ToList(),
            sbor.OrdersWithoutCourier);
    }
}
