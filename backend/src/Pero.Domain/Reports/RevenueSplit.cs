using Pero.Domain.Shipping;

namespace Pero.Domain.Reports;

/// <summary>
/// Седемте суми на „Приходи“ и броят поръчки — за една поръчка, за ден или
/// за цял период. Сборът на две е сбор поле по поле.
/// </summary>
/// <param name="Gross">Брутни продажби: продуктите без ДДС, преди отстъпката.</param>
/// <param name="Returns">Върнати: чистото на върнатите поръчки.</param>
/// <param name="Coupons">Отстъпки от купони, без ДДС.</param>
/// <param name="Net">Чисти продажби — същото число като в „Продукти“.</param>
/// <param name="Vat">ДДС на продуктите и на доставката.</param>
/// <param name="Shipping">Доставката без ДДС.</param>
/// <param name="Total">Общо продажби: чисти + ДДС + доставка.</param>
/// <param name="Orders">Поръчки без върнатите.</param>
public readonly record struct RevenueSums(
    decimal Gross,
    decimal Returns,
    decimal Coupons,
    decimal Net,
    decimal Vat,
    decimal Shipping,
    decimal Total,
    int Orders)
{
    public static readonly RevenueSums Nula = default;

    public static RevenueSums operator +(RevenueSums a, RevenueSums b) =>
        new(
            a.Gross + b.Gross,
            a.Returns + b.Returns,
            a.Coupons + b.Coupons,
            a.Net + b.Net,
            a.Vat + b.Vat,
            a.Shipping + b.Shipping,
            a.Total + b.Total,
            a.Orders + b.Orders);

    public static RevenueSums Sbor(IEnumerable<RevenueSums> sumi) =>
        sumi.Aggregate(Nula, (dosega, sledvashta) => dosega + sledvashta);
}

/// <summary>
/// Разделянето на една поръчка на седемте суми на „Приходи“ (задача
/// „Анализи → Приходи“, 2.1).
///
/// **Всяко парче се дели веднъж и повече нищо не се закръгля.** Парчетата са
/// редовете (с частта им от отстъпката, <see cref="NetLines.Razpredeli"/>) и
/// доставката. Всеки ред дава брутно и чисто през <see cref="VatBreakdown"/>,
/// а отстъпката и данъкът са разлики — затова за всяка поръчка, ден и период
/// важат точно:
///
/// - чисти = брутни − върнати − отстъпки;
/// - общо = чисти + ДДС + доставка;
/// - за невърната поръчка общо = редовете − отстъпката + доставката, тоест
///   платеното от клиента.
///
/// Чистото на реда е същото като в „Продукти“ (`NetLines.Smetni`), затова
/// „Чисти продажби“ е едно число на двете страници.
///
/// **Върнатата поръчка** (Р261: само състояние „Върната“) остава в деня на
/// поръчката: брутното и отстъпката влизат, „Върнати“ е чистото ѝ, а чисти,
/// ДДС, доставка, общо и поръчки са нула. Така ден с връщане не става
/// отрицателен, а равенствата важат и за него.
/// </summary>
public static class RevenueSplit
{
    /// <param name="otstapka">Отстъпката на поръчката (`Order.Discount`), с ДДС.</param>
    /// <param name="redove">Редовете: стойност с ДДС и ставката на реда.</param>
    /// <param name="dostavka">`Order.ShippingCost`, с ДДС.</param>
    /// <param name="stavkaNaPorachkata">`Order.VatRate` — ставката на доставката.</param>
    /// <param name="varnata">Поръчката е със състояние „Върната“.</param>
    public static RevenueSums Smetni(
        decimal otstapka,
        IReadOnlyList<NetLineInput> redove,
        decimal dostavka,
        decimal stavkaNaPorachkata,
        bool varnata)
    {
        var chasti = NetLines.Razpredeli(otstapka, redove);

        decimal brutni = 0m;
        decimal chisti = 0m;
        decimal ddsNaRedovete = 0m;

        for (var i = 0; i < redove.Count; i++)
        {
            var red = redove[i];
            var sledOtstapkata = red.LineTotal - chasti[i];
            var chisto = VatBreakdown.Ot(sledOtstapkata, red.VatRate).SBezDanak;

            brutni += VatBreakdown.Ot(red.LineTotal, red.VatRate).SBezDanak;
            chisti += chisto;
            ddsNaRedovete += sledOtstapkata - chisto;
        }

        var otstapki = brutni - chisti;

        if (varnata)
        {
            return new RevenueSums(brutni, chisti, otstapki, 0m, 0m, 0m, 0m, 0);
        }

        var zaDostavkata = VatBreakdown.Ot(dostavka, stavkaNaPorachkata);
        var dds = ddsNaRedovete + zaDostavkata.Danak;

        return new RevenueSums(
            brutni,
            0m,
            otstapki,
            chisti,
            dds,
            zaDostavkata.SBezDanak,
            chisti + dds + zaDostavkata.SBezDanak,
            1);
    }
}
