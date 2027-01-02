using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Pero.Application.Common.Interfaces;
using Pero.Domain.Common;
using Pero.Domain.Orders;
using Pero.Domain.Reports;

namespace Pero.Application.Reports;

/// <summary>Разделена поръчка (`RevenueSplit`) с двата си белега.</summary>
/// <param name="Red">Моментът и седемте суми.</param>
/// <param name="CouponId">Купонът, с който е поръчана; `null` — без купон или само текст.</param>
/// <param name="CouponCode">Текстът на кода, както е в поръчката.</param>
/// <param name="Varnata">Със състояние „Върната“ (Р261).</param>
/// <param name="VPerioda">
/// Белезите са два, не „или-или“: „Персонален“ над 365 дни с „Предходна
/// година“ се застъпва с периода, и поръчка от застъпа е и в двете.
/// </param>
internal sealed record ReportRevenueOrder(
    Guid OrderId,
    RevenueLine Red,
    Guid? CouponId,
    string? CouponCode,
    bool Varnata,
    bool VPerioda,
    bool VSravnenieto);

/// <summary>
/// Поръчките на „Приходи“, вече разделени на седемте суми — общото четене на
/// „Приходи“ и „Кодове за отстъпка“ (задача „Анализи → четири справки“, Етап 1).
///
/// Правилото за поръчките е `RevenueOrders.ZaPrihodi`: без отказаните и без
/// кошчето, С ВЪРНАТИТЕ. **Една заявка** — редовете на поръчките в периода или
/// в сравнението, само нужните полета; разделянето е в паметта. Без сравнение
/// условието чете само периода и никоя поръчка не носи белег „в сравнението“.
/// </summary>
internal static class ReportRevenueOrders
{
    /// <param name="porachkite">Още условие за поръчките, освен `RevenueOrders.ZaPrihodi`.</param>
    public static async Task<List<ReportRevenueOrder>> ProchetiAsync(
        IPeroDbContext context,
        Period period,
        Period? sravnenie,
        Expression<Func<Order, bool>>? porachkite,
        CancellationToken cancellationToken)
    {
        var (ot1, do1) = ReportSelection.UtcBounds(period);
        var imaSravnenie = sravnenie is not null;
        var (ot2, do2) = sravnenie is { } s ? ReportSelection.UtcBounds(s) : (ot1, do1);

        var porachki = ReportSelection.VPeriodaIliSravnenieto(
            context.Orders.AsNoTracking().Where(RevenueOrders.ZaPrihodi),
            period,
            sravnenie);

        if (porachkite is not null)
        {
            porachki = porachki.Where(porachkite);
        }

        var redove = await context.OrderItems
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
                red.Order.CouponId,
                red.Order.CouponCode,
                red.LineTotal,
                red.VatRate,
            })
            .ToListAsync(cancellationToken);

        return redove
            .GroupBy(red => red.OrderId)
            .Select(grupa =>
            {
                var parvi = grupa.First();
                var varnata = RevenueOrders.EVarnata(parvi.Status);
                var sumi = RevenueSplit.Smetni(
                    parvi.Discount,
                    grupa.Select(red => new NetLineInput(red.Id, red.LineTotal, red.VatRate)).ToList(),
                    parvi.ShippingCost,
                    parvi.StavkaNaPorachkata,
                    varnata);

                return new ReportRevenueOrder(
                    grupa.Key,
                    new RevenueLine(parvi.Moment, sumi),
                    parvi.CouponId,
                    parvi.CouponCode,
                    varnata,
                    parvi.Moment >= ot1 && parvi.Moment < do1,
                    imaSravnenie && parvi.Moment >= ot2 && parvi.Moment < do2);
            })
            .ToList();
    }
}
