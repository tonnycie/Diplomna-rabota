using Pero.Domain.Shipping;

namespace Pero.UnitTests.Shipping;

public class PaymentCompatibilityTests
{
    /// <summary>
    /// Критерий 8: наложен платеж не се предлага при доставка до автомат.
    /// Автоматът не приема пари — това е свойство на механизма, не избор.
    /// </summary>
    [Fact]
    public void Nalozhen_platezh_ne_varvi_s_avtomat()
    {
        Assert.False(
            PaymentCompatibility.Varvi(PaymentCodes.NalozhenPlatezh, ShippingCodes.DoAvtomat));

        Assert.NotNull(
            PaymentCompatibility.Prichina(PaymentCodes.NalozhenPlatezh, ShippingCodes.DoAvtomat));
    }

    [Fact]
    public void Nalozhen_platezh_varvi_s_ofis_i_s_adres()
    {
        Assert.True(PaymentCompatibility.Varvi(PaymentCodes.NalozhenPlatezh, ShippingCodes.DoOfis));
        Assert.True(PaymentCompatibility.Varvi(PaymentCodes.NalozhenPlatezh, ShippingCodes.DoAdres));
    }

    [Fact]
    public void Kartata_i_bankoviyat_prevod_varvyat_s_vsichko()
    {
        foreach (var dostavka in new[]
        {
            ShippingCodes.DoOfis,
            ShippingCodes.DoAdres,
            ShippingCodes.DoAvtomat,
        })
        {
            Assert.True(PaymentCompatibility.Varvi(PaymentCodes.Karta, dostavka));
            Assert.True(PaymentCompatibility.Varvi(PaymentCodes.BankovPrevod, dostavka));
        }
    }

    /// <summary>
    /// Непознат код се приема за съвместим: търговец, който добави четвърти
    /// метод, не бива да открие, че нито едно плащане не работи с него.
    /// </summary>
    [Fact]
    public void Nepoznat_kod_e_savmestim()
    {
        Assert.True(PaymentCompatibility.Varvi("nova-sistema", "nov-metod"));
        Assert.Null(PaymentCompatibility.Prichina("nova-sistema", "nov-metod"));
    }

    [Fact]
    public void Prichinata_e_na_balgarski_i_kazva_kakvo_da_se_napravi()
    {
        var prichina = PaymentCompatibility.Prichina(
            PaymentCodes.NalozhenPlatezh,
            ShippingCodes.DoAvtomat)!;

        Assert.Contains("Избери", prichina);
    }
}
