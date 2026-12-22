using Pero.Domain.Orders;

namespace Pero.UnitTests.Orders;

/// <summary>
/// Сметката на поръчката — РЕДЪТ на смятане е предметът.
///
/// Четирите стъпки са решения, не последователност: отстъпката пада върху
/// междинната сума (Р131), прагът чете сумата СЛЕД нея (Р132), ДДС се смята от
/// общото (Р112) и доставката влиза в основата (Р113).
///
/// Разменен ред дава други числа. Тестовете тук са точно за това — всеки
/// проверява една от четирите стъпки поотделно.
/// </summary>
public class OrderTotalsTests
{
    private const decimal Prag = 50m;
    private const decimal Dds = 0.20m;
    private const decimal CenaDostavka = 1.99m;

    private static OrderTotalsFacts Smetni(
        decimal suma,
        decimal otstapka = 0m,
        decimal? svoyPrag = null,
        decimal obshtPrag = Prag) =>
        OrderTotals.Smetni(suma, otstapka, CenaDostavka, svoyPrag, obshtPrag, Dds);

    // --- Стъпка 1: отстъпката пада върху междинната сума ----------------------

    [Fact]
    public void Bez_kupon_sumite_sa_prosti()
    {
        var smetka = Smetni(suma: 30m);

        Assert.Equal(30m, smetka.MezhdinnaSuma);
        Assert.Equal(0m, smetka.Otstapka);
        Assert.Equal(30m, smetka.SledOtstapka);
        Assert.Equal(CenaDostavka, smetka.Dostavka);
        Assert.Equal(31.99m, smetka.Obshto);
    }

    [Fact]
    public void Otstapkata_svalya_mezhdinnata_suma()
    {
        var smetka = Smetni(suma: 100m, otstapka: 15m);

        Assert.Equal(15m, smetka.Otstapka);
        Assert.Equal(85m, smetka.SledOtstapka);
    }

    /// <summary>
    /// Отстъпката НЕ пипа доставката (Р131): доставка с отстъпка би значела,
    /// че прагът се смята два пъти.
    /// </summary>
    [Fact]
    public void Otstapkata_ne_pipa_cenata_na_dostavkata()
    {
        var smetka = Smetni(suma: 30m, otstapka: 10m);

        Assert.Equal(CenaDostavka, smetka.Dostavka);
        Assert.Equal(30m, smetka.MezhdinnaSuma);
        Assert.Equal(21.99m, smetka.Obshto);
    }

    [Fact]
    public void Otstapka_nad_sumata_se_ogranichava_do_neya()
    {
        var smetka = Smetni(suma: 20m, otstapka: 50m);

        Assert.Equal(20m, smetka.Otstapka);
        Assert.Equal(0m, smetka.SledOtstapka);

        // Сумата пада до нула, но доставката остава: куриерът не работи даром.
        Assert.Equal(CenaDostavka, smetka.Dostavka);
    }

    // --- Стъпка 2: прагът чете сумата СЛЕД отстъпката -------------------------

    /// <summary>
    /// Сърцевината на Р132. Поръчка за 55 € при праг 50 € има безплатна
    /// доставка. Купон за 20 € я сваля до 35 — и доставката вече СЕ ПЛАЩА.
    ///
    /// Иначе магазинът плаща два пъти: веднъж отстъпката, втори път куриера.
    /// </summary>
    [Fact]
    public void Kupon_koyto_svalya_pod_praga_vrashta_cenata_na_dostavkata()
    {
        var bezKupon = Smetni(suma: 55m);

        Assert.True(bezKupon.BezplatnaDostavka);
        Assert.Equal(0m, bezKupon.Dostavka);

        var sKupon = Smetni(suma: 55m, otstapka: 20m);

        Assert.False(sKupon.BezplatnaDostavka);
        Assert.Equal(CenaDostavka, sKupon.Dostavka);
    }

    /// <summary>
    /// И това СЕ КАЗВА на екрана, преди клиентът да натисне. Флагът е
    /// единствената причина сметката да поглежда назад към несъстоялия се
    /// случай.
    /// </summary>
    [Fact]
    public void Kogato_kuponat_sabori_praga_smetkata_go_kazva()
    {
        var smetka = Smetni(suma: 55m, otstapka: 20m);

        Assert.True(smetka.PragatPadna);
    }

    [Fact]
    public void Kupon_koyto_ne_sabarya_praga_ne_vdiga_flaga()
    {
        var smetka = Smetni(suma: 100m, otstapka: 20m);

        Assert.True(smetka.BezplatnaDostavka);
        Assert.False(smetka.PragatPadna);
    }

    [Fact]
    public void Bez_kupon_flagat_nikoga_ne_se_vdiga()
    {
        Assert.False(Smetni(suma: 30m).PragatPadna);
        Assert.False(Smetni(suma: 100m).PragatPadna);
    }

    /// <summary>
    /// Поръчка, която и без това е под прага, не „пада“ заради купона: тя си
    /// е плащала доставката.
    /// </summary>
    [Fact]
    public void Porachka_i_bez_tova_pod_praga_ne_e_sabaryana_ot_kupona()
    {
        var smetka = Smetni(suma: 30m, otstapka: 10m);

        Assert.False(smetka.BezplatnaDostavka);
        Assert.False(smetka.PragatPadna);
    }

    [Fact]
    public void Suma_tochno_na_praga_sled_otstapkata_e_dostignat_prag()
    {
        var smetka = Smetni(suma: 60m, otstapka: 10m);

        Assert.Equal(50m, smetka.SledOtstapka);
        Assert.True(smetka.BezplatnaDostavka);
    }

    /// <summary>
    /// Своят праг на метода бие общия (Етап 11) и тук продължава да го бие:
    /// метод със свой праг от 100 € не става безплатен на 55.
    /// </summary>
    [Fact]
    public void Svoyat_prag_na_metoda_bie_obshtia_i_v_porachkata()
    {
        var smetka = Smetni(suma: 55m, svoyPrag: 100m);

        Assert.False(smetka.BezplatnaDostavka);
        Assert.Equal(CenaDostavka, smetka.Dostavka);
    }

    // --- Стъпки 3 и 4: ДДС от общото, с доставката вътре ----------------------

    /// <summary>
    /// Дългът от Етап 11, критерий 10. Доставката е облагаема услуга; основата
    /// без нея би направила фактурата невярна.
    /// </summary>
    [Fact]
    public void Dostavkata_vliza_v_osnovata_za_dds()
    {
        var smetka = Smetni(suma: 30m);

        Assert.Equal(31.99m, smetka.Obshto);
        Assert.Equal(smetka.Obshto, smetka.DanachnaOsnova + smetka.Danak);

        // Основата без доставката би била 25,00. С нея е повече.
        Assert.True(smetka.DanachnaOsnova > 25m);
    }

    [Theory]
    [InlineData(10)]
    [InlineData(19.99)]
    [InlineData(49.99)]
    [InlineData(50)]
    [InlineData(123.45)]
    [InlineData(1420)]
    public void Osnova_plyus_danak_dava_tochno_obshtoto(double suma)
    {
        var smetka = Smetni((decimal)suma);

        Assert.Equal(smetka.Obshto, smetka.DanachnaOsnova + smetka.Danak);
    }

    [Fact]
    public void Dds_se_smyata_ot_OBSHTOTO_a_ne_ot_mezhdinnata_suma()
    {
        var smetka = Smetni(suma: 30m);

        // Ако данъкът се смяташе от междинната сума, щеше да е 5,00.
        // От общото (31,99) е повече.
        Assert.True(smetka.Danak > 5m);
    }

    [Fact]
    public void Pri_bezplatna_dostavka_osnovata_e_samo_ot_stokata()
    {
        var smetka = Smetni(suma: 120m);

        Assert.True(smetka.BezplatnaDostavka);
        Assert.Equal(120m, smetka.Obshto);
        Assert.Equal(120m, smetka.DanachnaOsnova + smetka.Danak);
    }

    // --- Зачертаното число ----------------------------------------------------

    /// <summary>
    /// Пълната цена остава в сметката дори когато доставката е безплатна:
    /// макетът иска зачертано число до „Безплатна“, за да се види спестеното.
    /// </summary>
    [Fact]
    public void Palnata_cena_ostava_za_zachertavane()
    {
        var smetka = Smetni(suma: 120m);

        Assert.Equal(0m, smetka.Dostavka);
        Assert.Equal(CenaDostavka, smetka.PalnaDostavka);
    }

    // --- Ръбове ---------------------------------------------------------------

    [Fact]
    public void Prazna_kolichka_ne_dava_otricatelni_chisla()
    {
        var smetka = Smetni(suma: 0m, otstapka: 10m);

        Assert.Equal(0m, smetka.MezhdinnaSuma);
        Assert.Equal(0m, smetka.Otstapka);
        Assert.Equal(0m, smetka.SledOtstapka);
    }

    [Fact]
    public void Otricatelna_otstapka_se_chete_kato_nula()
    {
        var smetka = Smetni(suma: 100m, otstapka: -20m);

        Assert.Equal(0m, smetka.Otstapka);
        Assert.Equal(100m, smetka.SledOtstapka);
    }

    /// <summary>
    /// Общ праг нула значи „няма праг“ (Р101 от Етап 10) и доставката СЕ
    /// плаща. Изтрита настройка не бива да направи доставката безплатна
    /// мълчаливо.
    /// </summary>
    [Fact]
    public void Obsht_prag_nula_ne_pravi_dostavkata_bezplatna()
    {
        var smetka = Smetni(suma: 1000m, obshtPrag: 0m);

        Assert.False(smetka.BezplatnaDostavka);
        Assert.Equal(CenaDostavka, smetka.Dostavka);
    }

    /// <summary>
    /// Свой праг нула обаче значи „винаги безплатна“ — изричен избор на
    /// търговеца. Същата нула, различен смисъл на двете места.
    /// </summary>
    [Fact]
    public void Svoy_prag_nula_pravi_dostavkata_bezplatna()
    {
        var smetka = Smetni(suma: 5m, svoyPrag: 0m);

        Assert.True(smetka.BezplatnaDostavka);
        Assert.Equal(0m, smetka.Dostavka);
    }
}
