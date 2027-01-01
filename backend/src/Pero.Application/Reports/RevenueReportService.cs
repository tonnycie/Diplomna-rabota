using Microsoft.EntityFrameworkCore;
using Pero.Application.Common.Interfaces;
using Pero.Application.Common.Models;
using Pero.Domain.Common;
using Pero.Domain.Reports;

namespace Pero.Application.Reports;

/// <summary>
/// „Анализи → Приходи“ (задача „Анализи → Приходи“, Етап 3).
///
/// **Една заявка носи цялата страница** (Р269): картите, графиката и
/// таблицата са от едни и същи точки. Над година екранът е по седмица или
/// месец, затова редовете на таблицата са най-много 366 и при 10 години, и
/// „От началото“. Картата не може да се размине с таблицата.
///
/// **Всяко число е сбор от разделени поръчки** (`RevenueSplit`): всяка
/// поръчка се дели веднъж на седемте суми, а кофите, картите и сборът само
/// събират. „Чисти продажби“ и „Поръчки“ са същите числа като в „Продукти“:
/// чистото на реда е същото (`NetLines`), а поръчка без редове не се брои и
/// тук, защото се четат редовете.
///
/// **Броят SQL заявки е постоянен:** една — редовете на поръчките за периода
/// и за сравнението заедно, само нужните полета. „От началото“ праща и втора:
/// денят на първата поръчка (`ReportSelection.ResolveAsync`).
/// </summary>
public class RevenueReportService : IRevenueReportService
{
    private readonly IPeroDbContext _context;
    private readonly IDateTime _chasovnik;

    public RevenueReportService(IPeroDbContext context, IDateTime chasovnik)
    {
        _context = context;
        _chasovnik = chasovnik;
    }

    public async Task<Result<RevenueReportSummary>> SummaryAsync(
        RevenueReportQuery query,
        CancellationToken cancellationToken = default)
    {
        var izbor = await IzborAsync(query, cancellationToken);

        if (izbor.Error is { } greshka)
        {
            return Result<RevenueReportSummary>.Failure(greshka.Code, greshka.Text);
        }

        var porachki = await PorachkiAsync(izbor.Period, izbor.Comparison, cancellationToken);
        var grupa = ReportGroups.Izberi(izbor.Period.Dni, query.Group);
        var sega = Smetni(izbor.Period, grupa, porachki.Where(porachka => porachka.VPerioda));

        // Без сравнение („От началото“) точките му са празни, а картите — без процент.
        Smetka? predi = izbor.Comparison is { } sravnenie
            ? Smetni(sravnenie, grupa, porachki.Where(porachka => porachka.VSravnenieto))
            : null;

        return Result<RevenueReportSummary>.Success(new RevenueReportSummary(
            izbor.Today,
            new ReportRange(izbor.Period.Ot, izbor.Period.Do),
            izbor.Comparison is { } s ? new ReportRange(s.Ot, s.Do) : null,
            grupa,
            ReportGroups.Razresheni(izbor.Period.Dni),
            new RevenueCards(
                ReportCard.Of(sega.Sbor.Gross, predi?.Sbor.Gross),
                ReportCard.Of(sega.Sbor.Returns, predi?.Sbor.Returns),
                ReportCard.Of(sega.Sbor.Coupons, predi?.Sbor.Coupons),
                ReportCard.Of(sega.Sbor.Net, predi?.Sbor.Net),
                ReportCard.Of(sega.Sbor.Vat, predi?.Sbor.Vat),
                ReportCard.Of(sega.Sbor.Shipping, predi?.Sbor.Shipping),
                ReportCard.Of(sega.Sbor.Total, predi?.Sbor.Total)),
            sega.Tochki,
            predi?.Tochki ?? [],
            sega.Totals,
            ReportGroups.RazresheniZaFayl(izbor.Period.Dni)
                .Select(vid => new ReportFileGroup(vid, ReportPoints.KolkoKofi(izbor.Period, vid)))
                .ToList()));
    }

    public async Task<Result<RevenueReportAll>> AllAsync(
        RevenueReportQuery query,
        CancellationToken cancellationToken = default)
    {
        var izbor = await IzborAsync(query, cancellationToken);

        if (izbor.Error is { } greshka)
        {
            return Result<RevenueReportAll>.Failure(greshka.Code, greshka.Text);
        }

        // Видът на реда за файла (Р276, Р277): празното е както на екрана,
        // позволеното — каквото е поискано, другото е отказ. Човек, поискал
        // дни, не бива да получи месеци.
        var razresheni = ReportGroups.RazresheniZaFayl(izbor.Period.Dni);
        var grupa = string.IsNullOrWhiteSpace(query.Group)
            ? ReportGroups.Izberi(izbor.Period.Dni, null)
            : query.Group;

        if (!razresheni.Contains(grupa, StringComparer.Ordinal))
        {
            return Result<RevenueReportAll>.Failure(
                "report.unknown_group",
                $"Непознат вид ред. Възможните за този период са: {string.Join(" · ", razresheni.Select(ReportText.VidRed))}.");
        }

        var porachki = await PorachkiAsync(izbor.Period, null, cancellationToken);
        var smetka = Smetni(izbor.Period, grupa, porachki);

        return Result<RevenueReportAll>.Success(new RevenueReportAll(
            new ReportRange(izbor.Period.Ot, izbor.Period.Do),
            grupa,
            smetka.Tochki,
            smetka.Totals));
    }

    private Task<ReportSelection> IzborAsync(RevenueReportQuery query, CancellationToken cancellationToken) =>
        ReportSelection.ResolveAsync(
            _context,
            query.Preset,
            query.From,
            query.To,
            query.Compare,
            ShopTime.DateOf(_chasovnik.Now),
            cancellationToken);

    /// <summary>Точките на един период и сборът им — общото на страницата и на файла.</summary>
    private sealed record Smetka(IReadOnlyList<RevenuePointDto> Tochki, RevenueSums Sbor, RevenueTotals Totals);

    /// <summary>
    /// Кофите и сборът. Сборът е сборът на ТОЧКИТЕ, не отделна сметка: така
    /// картата, графиката, таблицата, сборният ред и файлът не могат да се разминат.
    /// </summary>
    private static Smetka Smetni(Period period, string grupa, IEnumerable<Porachka> porachki)
    {
        var tochki = RevenuePoints.Postroy(period, grupa, porachki.Select(porachka => porachka.Red));
        var sbor = RevenueSums.Sbor(tochki.Select(tochka => tochka.Sumi));

        return new Smetka(
            tochki.Select(Dto).ToList(),
            sbor,
            new RevenueTotals(
                tochki.Count,
                sbor.Orders,
                sbor.Gross,
                sbor.Returns,
                sbor.Coupons,
                sbor.Net,
                sbor.Vat,
                sbor.Shipping,
                sbor.Total));
    }

    /// <summary>Разделена поръчка с двата си белега.</summary>
    /// <param name="VPerioda">
    /// Белезите са два, не „или-или“: „Персонален“ над 365 дни с „Предходна
    /// година“ се застъпва с периода, и поръчка от застъпа е и в двете.
    /// </param>
    private sealed record Porachka(RevenueLine Red, bool VPerioda, bool VSravnenieto);

    /// <summary>
    /// ЕДНА заявка: редовете на поръчките за „Приходи“ (без отказаните и без
    /// кошчето, с върнатите — `RevenueOrders.ZaPrihodi`) в периода или в
    /// сравнението. Разделянето е в паметта. Без сравнение условието чете само
    /// периода и никоя поръчка не носи белег „в сравнението“.
    /// </summary>
    private async Task<List<Porachka>> PorachkiAsync(
        Period period,
        Period? sravnenie,
        CancellationToken cancellationToken)
    {
        var (ot1, do1) = ReportSelection.UtcBounds(period);
        var imaSravnenie = sravnenie is not null;
        var (ot2, do2) = sravnenie is { } s ? ReportSelection.UtcBounds(s) : (ot1, do1);

        var porachki = ReportSelection.VPeriodaIliSravnenieto(
            _context.Orders.AsNoTracking().Where(RevenueOrders.ZaPrihodi),
            period,
            sravnenie);

        var redove = await _context.OrderItems
            .AsNoTracking()
            .Where(red => porachki.Any(porachka => porachka.Id == red.OrderId))
            .Select(red => new
            {
                red.Id,
                red.OrderId,
                Moment = red.Order!.CreatedAt,
                red.Order.Status,
                red.Order.Discount,
                red.Order.ShippingCost,
                StavkaNaPorachkata = red.Order.VatRate,
                red.LineTotal,
                red.VatRate,
            })
            .ToListAsync(cancellationToken);

        return redove
            .GroupBy(red => red.OrderId)
            .Select(grupa =>
            {
                var parvi = grupa.First();
                var sumi = RevenueSplit.Smetni(
                    parvi.Discount,
                    grupa.Select(red => new NetLineInput(red.Id, red.LineTotal, red.VatRate)).ToList(),
                    parvi.ShippingCost,
                    parvi.StavkaNaPorachkata,
                    RevenueOrders.EVarnata(parvi.Status));

                return new Porachka(
                    new RevenueLine(parvi.Moment, sumi),
                    parvi.Moment >= ot1 && parvi.Moment < do1,
                    imaSravnenie && parvi.Moment >= ot2 && parvi.Moment < do2);
            })
            .ToList();
    }

    private static RevenuePointDto Dto(RevenuePoint tochka) =>
        new(
            tochka.Nachalo,
            tochka.Kray,
            tochka.Chas,
            tochka.Sumi.Orders,
            tochka.Sumi.Gross,
            tochka.Sumi.Returns,
            tochka.Sumi.Coupons,
            tochka.Sumi.Net,
            tochka.Sumi.Vat,
            tochka.Sumi.Shipping,
            tochka.Sumi.Total);
}
