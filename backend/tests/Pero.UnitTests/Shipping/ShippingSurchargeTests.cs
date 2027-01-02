using Pero.Domain.Orders;
using Pero.Domain.Shipping;

namespace Pero.UnitTests.Shipping;

/// <summary>
/// Надбавката на класа за доставка (задача „Доставка с карта и класове“, 2.1):
/// една за цялата поръчка, най-високата сред редовете в сумата.
/// </summary>
public class ShippingSurchargeTests
{
    [Fact]
    public void Bez_klasove_nyama_nadbavka()
    {
        var izbrana = ShippingSurcharge.Izberi(
        [
            new SurchargeLine(null, null, InTotal: true),
            new SurchargeLine(null, null, InTotal: true),
        ]);

        Assert.Null(izbrana);
    }

    [Fact]
    public void Pecheli_nay_visokata_ne_sborat()
    {
        // Пратката е една: три чупливи чаши не плащат три пъти (решение 6).
        var izbrana = ShippingSurcharge.Izberi(
        [
            new SurchargeLine("Чупливо", 1.50m, true),
            new SurchargeLine("Чупливо", 1.50m, true),
            new SurchargeLine("Обемно", 3.00m, true),
        ]);

        Assert.Equal(new SurchargeFacts("Обемно", 3.00m), izbrana);
    }

    [Fact]
    public void Red_izvan_sumata_ne_dava_nadbavka()
    {
        // Недостъпният ред не влиза в сумата (Р104) и не бива да оскъпи доставката.
        var izbrana = ShippingSurcharge.Izberi(
        [
            new SurchargeLine("Обемно", 3.00m, InTotal: false),
            new SurchargeLine("Чупливо", 1.50m, InTotal: true),
        ]);

        Assert.Equal(new SurchargeFacts("Чупливо", 1.50m), izbrana);
    }

    [Fact]
    public void Pri_ravni_pecheli_po_rannoto_ime()
    {
        var izbrana = ShippingSurcharge.Izberi(
        [
            new SurchargeLine("Чупливо", 2.00m, true),
            new SurchargeLine("Обемно", 2.00m, true),
        ]);

        // Ordinal: „О“ (U+041E) е преди „Ч“ (U+0427).
        Assert.Equal(new SurchargeFacts("Обемно", 2.00m), izbrana);
    }

    [Fact]
    public void Klas_s_nula_ne_dava_nishto()
    {
        var izbrana = ShippingSurcharge.Izberi(
        [
            new SurchargeLine("Стандартно", 0m, true),
            new SurchargeLine(null, null, true),
        ]);

        Assert.Null(izbrana);
    }

    [Fact]
    public void Prazna_kolichka_nyama_nadbavka()
    {
        Assert.Null(ShippingSurcharge.Izberi([]));
    }

    [Fact]
    public void Palnata_cena_e_metodat_plyus_nadbavkata()
    {
        var fakti = ShippingPrice.Smetni(1.99m, null, 50m, 23.80m, 1.50m);

        Assert.Equal(3.49m, fakti.Cena);
        Assert.Equal(3.49m, fakti.PalnaCena);
        Assert.Equal(1.50m, fakti.Nadbavka);
        Assert.False(fakti.Bezplatna);
    }

    [Fact]
    public void Nad_praga_nadbavka_nyama_a_zachertanata_ya_sadarzha()
    {
        // Безплатната доставка е безплатна докрай (решение 7).
        var fakti = ShippingPrice.Smetni(1.99m, null, 50m, 60m, 1.50m);

        Assert.Equal(0m, fakti.Cena);
        Assert.Equal(3.49m, fakti.PalnaCena);
        Assert.Equal(0m, fakti.Nadbavka);
        Assert.True(fakti.BezplatnaZaradiPraga);
    }

    [Fact]
    public void Metod_s_nulewa_cena_ostava_nula_i_s_klas()
    {
        var fakti = ShippingPrice.Smetni(0m, null, 50m, 23.80m, 1.50m);

        Assert.Equal(0m, fakti.Cena);
        Assert.Equal(0m, fakti.PalnaCena);
        Assert.Equal(0m, fakti.Nadbavka);
        Assert.True(fakti.Bezplatna);
    }

    [Fact]
    public void Bez_posleden_parametar_e_kakto_dosega()
    {
        Assert.Equal(
            ShippingPrice.Smetni(1.99m, null, 50m, 23.80m, 0m),
            ShippingPrice.Smetni(1.99m, null, 50m, 23.80m));
    }

    /// <summary>Шестте реда от таблицата на 2.1; общият праг е 50,00, ДДС 20%.</summary>
    [Theory]
    [InlineData(23.80, 0, 1.99, 0, 1.99, 1.99, 25.79, 21.49, 4.30, false)]
    [InlineData(23.80, 0, 1.99, 1.50, 3.49, 3.49, 27.29, 22.74, 4.55, false)]
    [InlineData(40.00, 0, 1.99, 3.00, 4.99, 4.99, 44.99, 37.49, 7.50, false)]
    [InlineData(60.00, 0, 1.99, 1.50, 0, 3.49, 60.00, 50.00, 10.00, false)]
    [InlineData(55.00, 10.00, 1.99, 1.50, 3.49, 3.49, 48.49, 40.41, 8.08, true)]
    [InlineData(23.80, 0, 0.00, 1.50, 0, 0, 23.80, 19.83, 3.97, false)]
    public void Shestte_reda_ot_tablicata(
        decimal kolichka,
        decimal kupon,
        decimal metod,
        decimal nadbavka,
        decimal dostavka,
        decimal zachertana,
        decimal obshto,
        decimal osnova,
        decimal dds,
        bool pragatPadna)
    {
        var fakti = OrderTotals.Smetni(kolichka, kupon, metod, null, 50m, 0.20m, nadbavka);

        Assert.Equal(dostavka, fakti.Dostavka);
        Assert.Equal(zachertana, fakti.PalnaDostavka);
        Assert.Equal(obshto, fakti.Obshto);
        Assert.Equal(osnova, fakti.DanachnaOsnova);
        Assert.Equal(dds, fakti.Danak);
        Assert.Equal(pragatPadna, fakti.PragatPadna);

        // Платената надбавка: нула, когато доставката е безплатна.
        Assert.Equal(dostavka == 0m ? 0m : nadbavka, fakti.Nadbavka);
    }

    [Fact]
    public void Tretiyat_red_sabira_dva_klasa_do_nay_visokiya()
    {
        var izbrana = ShippingSurcharge.Izberi(
        [
            new SurchargeLine("Чупливо", 1.50m, true),
            new SurchargeLine("Обемно", 3.00m, true),
        ]);

        var fakti = OrderTotals.Smetni(40.00m, 0m, 1.99m, null, 50m, 0.20m, izbrana?.Amount ?? 0m);

        Assert.Equal(4.99m, fakti.Dostavka);
        Assert.Equal(44.99m, fakti.Obshto);
    }
}
