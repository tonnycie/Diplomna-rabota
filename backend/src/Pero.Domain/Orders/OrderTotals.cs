using Pero.Domain.Shipping;

namespace Pero.Domain.Orders;

/// <param name="MezhdinnaSuma">Количката, преди каквото и да било.</param>
/// <param name="Otstapka">Колко сваля купонът.</param>
/// <param name="SledOtstapka">Междинната сума минус отстъпката.</param>
/// <param name="Dostavka">Цената на избрания метод СЛЕД прага.</param>
/// <param name="PalnaDostavka">Цената без прага — зачертаното число.</param>
/// <param name="BezplatnaDostavka">Нула ли е доставката и защо.</param>
/// <param name="Obshto">Онова, което клиентът плаща.</param>
/// <param name="DanachnaOsnova">Общото без ДДС.</param>
/// <param name="Danak">ДДС върху общото.</param>
/// <param name="PragatPadna">
/// Отстъпката ли свали поръчката под прага за безплатна доставка (Р132).
/// Екранът го КАЗВА, преди клиентът да натисне.
/// </param>
/// <param name="Nadbavka">
/// Надбавката на класа, която клиентът РЕАЛНО плаща — вътре в `Dostavka`;
/// нула при безплатна доставка (Р320).
/// </param>
public readonly record struct OrderTotalsFacts(
    decimal MezhdinnaSuma,
    decimal Otstapka,
    decimal SledOtstapka,
    decimal Dostavka,
    decimal PalnaDostavka,
    bool BezplatnaDostavka,
    decimal Obshto,
    decimal DanachnaOsnova,
    decimal Danak,
    bool PragatPadna,
    decimal Nadbavka = 0m);

/// <summary>
/// Сметката на поръчката — РЕДЪТ на смятане е правилото.
///
/// Четирите стъпки, в този ред, и всяка от тях е решение:
///
/// 1. **Отстъпката пада върху междинната сума**, не върху общото (Р131).
///    Доставка с отстъпка би значела, че прагът се смята два пъти.
///
/// 2. **Прагът за безплатна доставка се чете от сумата СЛЕД отстъпката**
///    (Р132). Купон за 20 € върху поръчка за 55 € при праг 50 € иначе дава
///    безплатна доставка при реално платени 35 — и магазинът плаща два пъти:
///    веднъж отстъпката, втори път куриера.
///
/// 3. **ДДС се смята от ОБЩАТА сума**, не ред по ред (Р112). Сбор от
///    закръглени данъци по редове се разминава с данъка върху сбора, а
///    разминаването е видимо в правен документ.
///
/// 4. **Доставката влиза в основата за ДДС** (Р113). Услугата по доставка е
///    облагаема; изваждането ѝ би направило фактурата невярна. Това затваря
///    критерий 10 на Етап 11, който тогава нямаше избран метод.
///
/// Разменен ред дава други числа. Затова тук няма никакъв вход от екрана —
/// само факти — и затова цялата сметка е покрита с единични тестове.
/// </summary>
public static class OrderTotals
{
    public static OrderTotalsFacts Smetni(
        decimal mezhdinnaSuma,
        decimal otstapka,
        decimal palnaCenaNaDostavkata,
        decimal? svoyPragNaMetoda,
        decimal obshtPrag,
        decimal stavkaDDS,
        decimal nadbavka = 0m)
    {
        var suma = Math.Max(0m, mezhdinnaSuma);

        // Отстъпката не може да надхвърли количката: поръчка с отрицателна
        // сума е искане магазинът да плати на клиента.
        var svaleno = Math.Round(Math.Clamp(otstapka, 0m, suma), 2, MidpointRounding.AwayFromZero);
        var sledOtstapka = suma - svaleno;

        // СТЪПКА 2: прагът чете сумата СЛЕД отстъпката.
        var cena = ShippingPrice.Smetni(
            palnaCenaNaDostavkata,
            svoyPragNaMetoda,
            obshtPrag,
            sledOtstapka,
            nadbavka);

        // Дали отстъпката е СЪБОРИЛА прага: без нея доставката щеше да е
        // безплатна, с нея — не. Това е единственото място, където сметката
        // поглежда назад към несъстоялия се случай, и то заради едно
        // изречение на екрана.
        var bezNeya = ShippingPrice.Smetni(
            palnaCenaNaDostavkata,
            svoyPragNaMetoda,
            obshtPrag,
            suma,
            nadbavka);

        var pragatPadna = svaleno > 0m && bezNeya.Bezplatna && !cena.Bezplatna;

        var obshto = sledOtstapka + cena.Cena;

        // СТЪПКА 3 и 4: ДДС от общото, с доставката вътре.
        var dds = VatBreakdown.Ot(obshto, stavkaDDS);

        return new OrderTotalsFacts(
            MezhdinnaSuma: suma,
            Otstapka: svaleno,
            SledOtstapka: sledOtstapka,
            Dostavka: cena.Cena,
            PalnaDostavka: cena.PalnaCena,
            BezplatnaDostavka: cena.Bezplatna,
            Obshto: obshto,
            DanachnaOsnova: dds.SBezDanak,
            Danak: dds.Danak,
            PragatPadna: pragatPadna,
            Nadbavka: cena.Nadbavka);
    }
}
