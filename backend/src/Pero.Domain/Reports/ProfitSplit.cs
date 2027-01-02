namespace Pero.Domain.Reports;

/// <summary>Ред от поръчка за печалбата.</summary>
/// <param name="Id">Ид-то на реда — решава равния остатък при отстъпката (<see cref="NetLines"/>).</param>
/// <param name="LineTotal">Стойността на реда с ДДС, с гравирането.</param>
/// <param name="VatRate">Ставката на реда.</param>
/// <param name="Quantity">Бройките — за себестойността.</param>
/// <param name="UnitCost">Доставната цена за брой без ДДС, преписана в деня на продажбата; `null` — няма.</param>
public readonly record struct ProfitLineInput(
    Guid Id,
    decimal LineTotal,
    decimal VatRate,
    int Quantity,
    decimal? UnitCost);

/// <summary>
/// Числата на „Печалба“ за една поръчка, ден или период. Сборът на две е сбор
/// поле по поле, затова картата, кофите и сборният ред не могат да се разминат.
/// </summary>
/// <param name="Net">Чисти продажби — същото число като в „Продукти“ и „Приходи“.</param>
/// <param name="NetWithoutCost">Чистото на редовете без доставна цена (Р326): не влиза в печалбата.</param>
/// <param name="Shipping">Доставката от клиента без ДДС — същото число като в „Приходи“.</param>
/// <param name="Cost">Себестойността: доставна цена × бройки, всеки ред до стотинка.</param>
/// <param name="Courier">Платеното на куриера без ДДС; липсващото е нула и се брои в <paramref name="OrdersWithoutCourier"/>.</param>
/// <param name="Profit">Печалбата преди данъци: чисти − без доставна цена + доставка − себестойност − куриер.</param>
/// <param name="Orders">Поръчки без върнатите — както в „Приходи“.</param>
/// <param name="LinesWithoutCost">Продадени редове без доставна цена (във върнатата поръчка няма продажба).</param>
/// <param name="OrdersWithoutCourier">Поръчки без платено на куриера, върнатите включително.</param>
public readonly record struct ProfitSums(
    decimal Net,
    decimal NetWithoutCost,
    decimal Shipping,
    decimal Cost,
    decimal Courier,
    decimal Profit,
    int Orders,
    int LinesWithoutCost,
    int OrdersWithoutCourier)
{
    public static readonly ProfitSums Nula = default;

    public static ProfitSums operator +(ProfitSums a, ProfitSums b) =>
        new(
            a.Net + b.Net,
            a.NetWithoutCost + b.NetWithoutCost,
            a.Shipping + b.Shipping,
            a.Cost + b.Cost,
            a.Courier + b.Courier,
            a.Profit + b.Profit,
            a.Orders + b.Orders,
            a.LinesWithoutCost + b.LinesWithoutCost,
            a.OrdersWithoutCourier + b.OrdersWithoutCourier);

    public static ProfitSums Sbor(IEnumerable<ProfitSums> sumi) =>
        sumi.Aggregate(Nula, (dosega, sledvashta) => dosega + sledvashta);
}

/// <summary>
/// Печалбата на една поръчка (2.6, Р325).
///
/// **Стъпва на `RevenueSplit` и `NetLines`, не на тяхно копие.** Чистото на
/// реда е същото число като в „Продукти“, а чистото и доставката на поръчката —
/// същите като в „Приходи“: иначе собственикът вижда две различни „Чисти
/// продажби“ за един месец и не вярва на нито едно.
///
/// Всичко е без ДДС: ДДС не е на магазина, той само минава през него.
///
/// **Върната поръчка:** продажби, доставка и себестойност са нула — стоката е
/// обратно в склада, — а платеното на куриера остава. Тя е загуба с размера на
/// куриера, и тъкмо това собственикът иска да вижда.
/// </summary>
public static class ProfitSplit
{
    /// <param name="otstapka">`Order.Discount`, с ДДС.</param>
    /// <param name="dostavka">`Order.ShippingCost`, с ДДС.</param>
    /// <param name="stavkaNaPorachkata">`Order.VatRate` — ставката на доставката.</param>
    /// <param name="varnata">Със състояние „Върната“ (Р261).</param>
    /// <param name="kurier">`Order.CourierCost`, без ДДС; `null` — не е въведено.</param>
    public static ProfitSums Smetni(
        decimal otstapka,
        IReadOnlyList<ProfitLineInput> redove,
        decimal dostavka,
        decimal stavkaNaPorachkata,
        bool varnata,
        decimal? kurier)
    {
        var platenoNaKuriera = kurier ?? 0m;
        var bezKurier = kurier is null ? 1 : 0;

        if (varnata)
        {
            return new ProfitSums(0m, 0m, 0m, 0m, platenoNaKuriera, -platenoNaKuriera, 0, 0, bezKurier);
        }

        var vhod = redove
            .Select(red => new NetLineInput(red.Id, red.LineTotal, red.VatRate))
            .ToList();

        var prihodi = RevenueSplit.Smetni(otstapka, vhod, dostavka, stavkaNaPorachkata, varnata: false);
        var chisti = NetLines.Smetni(otstapka, vhod);

        decimal bezCena = 0m;
        decimal sebestoynost = 0m;
        var redoveBezCena = 0;

        for (var i = 0; i < redove.Count; i++)
        {
            if (redove[i].UnitCost is { } edinichna)
            {
                sebestoynost += Math.Round(edinichna * redove[i].Quantity, 2, MidpointRounding.AwayFromZero);
            }
            else
            {
                bezCena += chisti[i].Chisto;
                redoveBezCena++;
            }
        }

        var pechalba = prihodi.Net - bezCena + prihodi.Shipping - sebestoynost - platenoNaKuriera;

        return new ProfitSums(
            prihodi.Net,
            bezCena,
            prihodi.Shipping,
            sebestoynost,
            platenoNaKuriera,
            pechalba,
            prihodi.Orders,
            redoveBezCena,
            bezKurier);
    }
}

/// <summary>Една поръчка, вече сметната (<see cref="ProfitSplit"/>), с момента си.</summary>
/// <param name="Moment">Кога е поръчката (UTC) — върнатата остава в деня на поръчката.</param>
public readonly record struct ProfitLine(DateTimeOffset Moment, ProfitSums Sumi);

/// <param name="Nachalo">Първият ден в кофата, изрязан до периода.</param>
/// <param name="Kray">Последният ден в кофата, изрязан до периода.</param>
/// <param name="Chas">Часът 0–23 по българско време; само при групиране по час.</param>
public readonly record struct ProfitPoint(DateOnly Nachalo, DateOnly Kray, int? Chas, ProfitSums Sumi);

/// <summary>
/// Точките на „Печалба“: числата за всеки час, ден, седмица или месец, с нули в
/// празните кофи. Кофите са общите на <see cref="ReportPoints"/>, затова денят
/// е същият като в „Приходи“.
/// </summary>
public static class ProfitPoints
{
    public static IReadOnlyList<ProfitPoint> Postroy(
        Period period,
        string grupirane,
        IEnumerable<ProfitLine> porachki) =>
        ReportPoints.Kofi(
            period,
            grupirane,
            porachki,
            porachka => porachka.Moment,
            (ot, doKoga, chas, vKofata) => new ProfitPoint(
                ot,
                doKoga,
                chas,
                ProfitSums.Sbor(vKofata.Select(porachka => porachka.Sumi))));
}
