using Pero.Domain.Orders;

namespace Pero.UnitTests.Orders;

/// <summary>
/// Машината на състоянията (Р128).
///
/// Таблицата влиза в Етап 12, макар преходите да са Етап 13: това е правило на
/// домейна, не екран. Записана по-късно, тя би трябвало да се сверява с вече
/// направени преходи — а дотогава някой ще е върнал доставена поръчка в „Нова“
/// от падащо меню.
/// </summary>
public class OrderStatusTests
{
    [Theory]
    [InlineData(OrderStatus.Nova, OrderStatus.Prieta)]
    [InlineData(OrderStatus.Nova, OrderStatus.Otkazana)]
    [InlineData(OrderStatus.Prieta, OrderStatus.Izpratena)]
    [InlineData(OrderStatus.Prieta, OrderStatus.Otkazana)]
    [InlineData(OrderStatus.Izpratena, OrderStatus.Dostavena)]
    public void Razreshenite_prehodi_minavat(string ot, string kam) =>
        Assert.True(OrderStatusTransitions.Mozhe(ot, kam));

    /// <summary>
    /// Напред се върви само с ЕДНА крачка: складът пише движение на всяка, а
    /// прескочена крачка значи липсващ документ.
    /// </summary>
    [Theory]
    [InlineData(OrderStatus.Nova, OrderStatus.Izpratena)]
    [InlineData(OrderStatus.Nova, OrderStatus.Dostavena)]
    [InlineData(OrderStatus.Prieta, OrderStatus.Dostavena)]
    public void Preskachane_na_krachka_ne_minava(string ot, string kam) =>
        Assert.False(OrderStatusTransitions.Mozhe(ot, kam));

    /// <summary>
    /// Назад изобщо не се върви. Поръчка, върната от „Изпратена“ в „Приета“,
    /// би значела, че куриерът е донесъл пратката обратно — а това е връщане,
    /// друг документ.
    /// </summary>
    [Theory]
    [InlineData(OrderStatus.Prieta, OrderStatus.Nova)]
    [InlineData(OrderStatus.Izpratena, OrderStatus.Prieta)]
    [InlineData(OrderStatus.Dostavena, OrderStatus.Izpratena)]
    public void Nazad_ne_se_varvi(string ot, string kam) =>
        Assert.False(OrderStatusTransitions.Mozhe(ot, kam));

    /// <summary>Отказ е възможен до предаването на куриера, не след него.</summary>
    [Fact]
    public void Izpratena_porachka_ne_se_otkazva()
    {
        Assert.False(OrderStatusTransitions.Mozhe(OrderStatus.Izpratena, OrderStatus.Otkazana));

        Assert.Contains(
            "връща",
            OrderStatusTransitions.Prichina(OrderStatus.Izpratena, OrderStatus.Otkazana),
            StringComparison.Ordinal);
    }

    // Етап 13 премести `Dostavena` измежду крайните: доставената поръчка може
    // да бъде върната. Крайни останаха отказаната и върнатата — двете, при
    // които стоката е отвъд всякакво движение.
    [Theory]
    [InlineData(OrderStatus.Otkazana)]
    [InlineData(OrderStatus.Vrasteno)]
    public void Ot_krayno_sastoyanie_nyama_izhod(string krayno)
    {
        Assert.True(OrderStatusTransitions.Kraino(krayno));
        Assert.Empty(OrderStatusTransitions.Otvsyakade(krayno));

        Assert.All(
            OrderStatus.Vsichki,
            kam => Assert.False(OrderStatusTransitions.Mozhe(krayno, kam)));
    }

    [Theory]
    [InlineData(OrderStatus.Nova)]
    [InlineData(OrderStatus.Prieta)]
    [InlineData(OrderStatus.Izpratena)]
    [InlineData(OrderStatus.Dostavena)]
    public void Tekushtite_sastoyaniya_ne_sa_kraini(string sastoyanie) =>
        Assert.False(OrderStatusTransitions.Kraino(sastoyanie));

    /// <summary>
    /// Панелът рисува `Otvsyakade` като бутони. Ако списъкът съдържаше преход,
    /// който `Mozhe` отказва, менюто щеше да предлага действие, което сървърът
    /// отхвърля — двата източника трябва да казват едно.
    /// </summary>
    [Fact]
    public void Spisakat_za_butonite_savpada_s_proverkata()
    {
        foreach (var ot in OrderStatus.Vsichki)
        {
            var predlozheni = OrderStatusTransitions.Otvsyakade(ot);

            Assert.All(predlozheni, kam => Assert.True(OrderStatusTransitions.Mozhe(ot, kam)));

            var razresheni = OrderStatus.Vsichki
                .Where(kam => OrderStatusTransitions.Mozhe(ot, kam))
                .ToList();

            Assert.Equal(razresheni.Count, predlozheni.Count);
        }
    }

    /// <summary>
    /// Отказът носи ПРИЧИНА, а успехът — не. Причина при разрешен преход би
    /// значела текст, който никой екран не показва, но всеки трябва да
    /// проверява дали е празен.
    /// </summary>
    [Fact]
    public void Prichina_ima_samo_pri_otkaz()
    {
        Assert.Empty(OrderStatusTransitions.Prichina(OrderStatus.Nova, OrderStatus.Prieta));

        foreach (var ot in OrderStatus.Vsichki)
        {
            foreach (var kam in OrderStatus.Vsichki.Where(kam => !OrderStatusTransitions.Mozhe(ot, kam)))
            {
                Assert.False(
                    string.IsNullOrWhiteSpace(OrderStatusTransitions.Prichina(ot, kam)),
                    $"Преходът {ot} → {kam} се отказва без причина.");
            }
        }
    }

    [Fact]
    public void Nepoznato_sastoyanie_ne_vodi_nikade()
    {
        Assert.False(OrderStatusTransitions.Mozhe("Izmisleno", OrderStatus.Prieta));
        Assert.Empty(OrderStatusTransitions.Otvsyakade("Izmisleno"));
    }

    /// <summary>
    /// Състоянието на плащането е ОТДЕЛНО поле (Р129) и не се смесва със
    /// състоянието на стоката: поръчка с банков превод е „Нова“ и „Чака
    /// плащане“ едновременно.
    /// </summary>
    [Fact]
    public void Dvata_nabora_sastoyaniya_ne_se_presichat()
    {
        Assert.Empty(OrderStatus.Vsichki.Intersect(PaymentStatus.Vsichki, StringComparer.Ordinal));
    }

    /// <summary>
    /// „При получаване“ НЕ е „чака“: нищо не се чака от клиента сега и
    /// поръчката тръгва веднага. Две отделни стойности, защото отчетът „кои
    /// поръчки чакат пари“ трябва да изключи наложените платежи.
    /// </summary>
    [Fact]
    public void Pri_poluchavane_e_razlichno_ot_chaka()
    {
        Assert.NotEqual(PaymentStatus.Chaka, PaymentStatus.PriPoluchavane);
        Assert.Contains(PaymentStatus.PriPoluchavane, PaymentStatus.Vsichki);
    }
}
