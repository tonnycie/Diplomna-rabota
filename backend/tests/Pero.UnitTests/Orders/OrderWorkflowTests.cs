using Pero.Domain.Orders;

namespace Pero.UnitTests.Orders;

public class OrderWorkflowTests
{
    [Fact]
    public void Priemaneto_minava_i_prashta_pismo()
    {
        var izhod = Proveri(OrderStatus.Nova, OrderStatus.Prieta);

        Assert.True(izhod.Mozhe);
        Assert.True(izhod.PrashtaPismo);
        Assert.False(izhod.VrashtaNalichnost);
    }

    /// <summary>
    /// Критерий 6: изпращане без товарителница се отказва.
    ///
    /// Номерът е единственото проследяване, което магазинът може да даде
    /// (Р107, Р154). Поръчка, отбелязана като изпратена без него, оставя
    /// клиента с „изпратена е“ и нищо повече.
    /// </summary>
    [Fact]
    public void Izprashtane_bez_tovaritelnica_se_otkazva()
    {
        var izhod = OrderWorkflow.Proveri(
            new PrehodFakti(OrderStatus.Prieta, OrderStatus.Izpratena, false, false));

        Assert.False(izhod.Mozhe);
        Assert.Equal("order.tracking_required", izhod.Kod);
    }

    [Fact]
    public void Izprashtane_s_tovaritelnica_minava()
    {
        var izhod = OrderWorkflow.Proveri(
            new PrehodFakti(OrderStatus.Prieta, OrderStatus.Izpratena, true, false));

        Assert.True(izhod.Mozhe);
        Assert.True(izhod.PrashtaPismo);
    }

    /// <summary>
    /// Писмо при ВСЕКИ разрешен преход (Р233, отменя Р152): изискване на
    /// собственика — клиентът винаги узнава. „Нова“ не е цел на преход.
    /// </summary>
    [Theory]
    [InlineData(OrderStatus.Prieta, true)]
    [InlineData(OrderStatus.Izpratena, true)]
    [InlineData(OrderStatus.Otkazana, true)]
    [InlineData(OrderStatus.Dostavena, true)]
    [InlineData(OrderStatus.Vrasteno, true)]
    [InlineData(OrderStatus.Nova, false)]
    public void Pismo_ima_pri_vseki_razreshen_prehod(string kam, bool ochakvano) =>
        Assert.Equal(ochakvano, OrderWorkflow.PrashtaLiPismo(kam));

    /// <summary>
    /// Критерий 3: отказът връща наличността. Връщането също — но то е друго
    /// събитие и затова е отделен вид движение.
    /// </summary>
    [Theory]
    [InlineData(OrderStatus.Otkazana, true)]
    [InlineData(OrderStatus.Vrasteno, true)]
    [InlineData(OrderStatus.Prieta, false)]
    [InlineData(OrderStatus.Izpratena, false)]
    [InlineData(OrderStatus.Dostavena, false)]
    public void Nalichnostta_se_vrashta_samo_pri_otkaz_i_vrashtane(string kam, bool ochakvano) =>
        Assert.Equal(ochakvano, OrderWorkflow.VrashtaLiNalichnost(kam));

    [Fact]
    public void Otkazat_vrashta_nalichnost_i_prashta_pismo()
    {
        var izhod = Proveri(OrderStatus.Nova, OrderStatus.Otkazana);

        Assert.True(izhod.Mozhe);
        Assert.True(izhod.VrashtaNalichnost);
        Assert.True(izhod.PrashtaPismo);
    }

    // --- Прозорецът на клиента (Р147) ----------------------------------------

    /// <summary>
    /// Критерий 4: клиентът отменя, докато поръчката е `Нова`.
    ///
    /// Това е обещанието на страницата „Готово“: „можем, докато поръчката не е
    /// предадена на куриера“.
    /// </summary>
    [Fact]
    public void Klientat_otmenya_nova_porachka()
    {
        var izhod = OrderWorkflow.Proveri(
            new PrehodFakti(OrderStatus.Nova, OrderStatus.Otkazana, false, true));

        Assert.True(izhod.Mozhe);
        Assert.True(izhod.VrashtaNalichnost);
    }

    [Fact]
    public void Klientat_ne_otmenya_prieta_porachka()
    {
        var izhod = OrderWorkflow.Proveri(
            new PrehodFakti(OrderStatus.Prieta, OrderStatus.Otkazana, false, true));

        Assert.False(izhod.Mozhe);
        Assert.Equal("order.cancel_too_late", izhod.Kod);

        // Съобщението не е „не може“, а казва какво да направи: поръчка в
        // обработка понякога все пак се спира, но по телефона.
        Assert.Contains("Обади", izhod.Saobshtenie, StringComparison.Ordinal);
    }

    /// <summary>
    /// Търговецът има по-широк прозорец от клиента: същият преход, който
    /// клиентът не може, минава от панела.
    /// </summary>
    [Fact]
    public void Targovecat_otmenya_i_prieta_porachka()
    {
        var izhod = Proveri(OrderStatus.Prieta, OrderStatus.Otkazana);

        Assert.True(izhod.Mozhe);
    }

    [Fact]
    public void Klientat_ne_mozhe_da_pravi_drugi_prehodi()
    {
        var izhod = OrderWorkflow.Proveri(
            new PrehodFakti(OrderStatus.Nova, OrderStatus.Prieta, false, true));

        Assert.False(izhod.Mozhe);
        Assert.Equal("order.invalid_transition", izhod.Kod);
    }

    // --- Машината от Етап 12 --------------------------------------------------

    [Fact]
    public void Prehod_izvan_mashinata_se_otkazva()
    {
        var izhod = Proveri(OrderStatus.Nova, OrderStatus.Dostavena);

        Assert.False(izhod.Mozhe);
        Assert.Equal("order.invalid_transition", izhod.Kod);
        Assert.False(string.IsNullOrWhiteSpace(izhod.Saobshtenie));
    }

    [Fact]
    public void Prehod_kam_sashtoto_sastoyanie_se_otkazva()
    {
        var izhod = Proveri(OrderStatus.Prieta, OrderStatus.Prieta);

        Assert.False(izhod.Mozhe);
        Assert.Equal("order.invalid_transition", izhod.Kod);
    }

    [Fact]
    public void Dostavenata_mozhe_da_bade_varnata()
    {
        var izhod = Proveri(OrderStatus.Dostavena, OrderStatus.Vrasteno);

        Assert.True(izhod.Mozhe);
        Assert.True(izhod.VrashtaNalichnost);

        // И връщането праща писмо (Р233): разписката, че магазинът го е
        // отбелязал — клиентът чака да узнае, че пратката му е пристигнала.
        Assert.True(izhod.PrashtaPismo);
    }

    /// <summary>
    /// Всеки отказ носи причина. Проверката е върху ЦЯЛАТА машина, за да не
    /// може нов преход да се появи без обяснение.
    /// </summary>
    [Fact]
    public void Vseki_otkaz_nosi_prichina()
    {
        foreach (var ot in OrderStatus.Vsichki)
        {
            foreach (var kam in OrderStatus.Vsichki)
            {
                var izhod = OrderWorkflow.Proveri(new PrehodFakti(ot, kam, true, false));

                if (!izhod.Mozhe)
                {
                    Assert.False(
                        string.IsNullOrWhiteSpace(izhod.Saobshtenie),
                        $"Преходът {ot} → {kam} отказва без причина.");

                    Assert.False(string.IsNullOrWhiteSpace(izhod.Kod));
                }
            }
        }
    }

    private static PrehodIzhod Proveri(string ot, string kam) =>
        OrderWorkflow.Proveri(new PrehodFakti(ot, kam, true, false));
}
