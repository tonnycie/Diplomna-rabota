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
/// таблицата са от едни и същи точки, а редовете на таблицата са най-много
/// 400 — колкото дни има най-дългият период. Затова картата не може да се
/// размине с таблицата.
///
/// **Всяко число е сбор от разделени поръчки** (`RevenueSplit`): всяка
/// поръчка се дели веднъж на седемте суми, а кофите, картите и сборът само
/// събират. „Чисти продажби“ и „Поръчки“ са същите числа като в „Продукти“:
/// чистото на реда е същото (`NetLines`), а поръчка без редове не се брои и
/// тук, защото се четат редовете.
///
/// **Броят SQL заявки е постоянен:** една — редовете на поръчките за периода
/// и за сравнението заедно, само нужните полета.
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
        var izbor = ReportSelection.Resolve(
            query.Preset,
            query.From,
            query.To,
            query.Compare,
            ShopTime.DateOf(_chasovnik.Now));

        if (izbor.Error is { } greshka)
        {
            return Result<RevenueReportSummary>.Failure(greshka.Code, greshka.Text);
        }

        var porachki = await PorachkiAsync(izbor, cancellationToken);
        var grupa = ReportGroups.Izberi(izbor.Period.Dni, query.Group);

        var tochki = RevenuePoints.Postroy(
            izbor.Period,
            grupa,
            porachki.Where(porachka => porachka.VPerioda).Select(porachka => porachka.Red));
        var tochkiNaSravnenieto = RevenuePoints.Postroy(
            izbor.Comparison,
            grupa,
            porachki.Where(porachka => porachka.VSravnenieto).Select(porachka => porachka.Red));

        // Картите са сборът на ТОЧКИТЕ, не отделна сметка: така картата,
        // графиката, таблицата и сборният ред не могат да се разминат.
        var sega = RevenueSums.Sbor(tochki.Select(tochka => tochka.Sumi));
        var predi = RevenueSums.Sbor(tochkiNaSravnenieto.Select(tochka => tochka.Sumi));

        return Result<RevenueReportSummary>.Success(new RevenueReportSummary(
            izbor.Today,
            new ReportRange(izbor.Period.Ot, izbor.Period.Do),
            new ReportRange(izbor.Comparison.Ot, izbor.Comparison.Do),
            grupa,
            ReportGroups.Razresheni(izbor.Period.Dni),
            new RevenueCards(
                ReportCard.Of(sega.Gross, predi.Gross),
                ReportCard.Of(sega.Returns, predi.Returns),
                ReportCard.Of(sega.Coupons, predi.Coupons),
                ReportCard.Of(sega.Net, predi.Net),
                ReportCard.Of(sega.Vat, predi.Vat),
                ReportCard.Of(sega.Shipping, predi.Shipping),
                ReportCard.Of(sega.Total, predi.Total)),
            tochki.Select(Dto).ToList(),
            tochkiNaSravnenieto.Select(Dto).ToList(),
            new RevenueTotals(
                tochki.Count,
                sega.Orders,
                sega.Gross,
                sega.Returns,
                sega.Coupons,
                sega.Net,
                sega.Vat,
                sega.Shipping,
                sega.Total)));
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
    /// сравнението. Разделянето е в паметта.
    /// </summary>
    private async Task<List<Porachka>> PorachkiAsync(ReportSelection izbor, CancellationToken cancellationToken)
    {
        var (ot1, do1) = ReportSelection.UtcBounds(izbor.Period);
        var (ot2, do2) = ReportSelection.UtcBounds(izbor.Comparison);

        var porachki = _context.Orders
            .AsNoTracking()
            .Where(RevenueOrders.ZaPrihodi)
            .Where(porachka =>
                (porachka.CreatedAt >= ot1 && porachka.CreatedAt < do1)
                || (porachka.CreatedAt >= ot2 && porachka.CreatedAt < do2));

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
                    parvi.Moment >= ot2 && parvi.Moment < do2);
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
