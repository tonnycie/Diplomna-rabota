using Pero.Domain.Common;
using Pero.Domain.Shipping;

namespace Pero.UnitTests.Shipping;

public class ShippingLimitsTests
{
    [Theory]
    [InlineData(" OFFICE ", "office")]
    [InlineData("Proba-1", "proba-1")]
    [InlineData(null, "")]
    public void Kodat_se_normalizira_predi_proverkata(string? surov, string ochakvan)
    {
        Assert.Equal(ochakvan, ShippingLimits.Kod(surov));
    }

    [Theory]
    [InlineData("office")]
    [InlineData("proba-1")]
    [InlineData("1-vi-kurier")]
    [InlineData("a")]
    public void Dobar_kod(string kod)
    {
        Assert.True(ShippingLimits.KodatEVaren(kod));
    }

    [Theory]
    [InlineData("")]
    [InlineData("-abc")]
    [InlineData("a b")]
    [InlineData("кирилица")]
    [InlineData("код_с_долна")]
    [InlineData("office!")]
    public void Losh_kod(string kod)
    {
        Assert.False(ShippingLimits.KodatEVaren(kod));
    }

    [Fact]
    public void Kodat_e_do_40_znaka()
    {
        Assert.True(ShippingLimits.KodatEVaren(new string('a', ShippingLimits.KodMaks)));
        Assert.False(ShippingLimits.KodatEVaren(new string('a', ShippingLimits.KodMaks + 1)));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1.99, true)]
    [InlineData(1.5, true)]
    [InlineData(1.999, false)]
    [InlineData(50.005, false)]
    public void Do_dva_znaka_sled_zapetayata(double chislo, bool ochakvano)
    {
        Assert.Equal(ochakvano, ShippingLimits.DoDvaZnaka((decimal)chislo));
    }
}

public class PaymentCompatibilityAutomatTests
{
    /// <summary>Решение 4: автоматът не приема пари, какъвто и да е кодът на метода.</summary>
    [Fact]
    public void Nalozhen_platezh_kam_avtomat_ne_varvi_i_pri_sobstven_metod()
    {
        Assert.False(PaymentCompatibility.Varvi(PaymentCodes.NalozhenPlatezh, "sobstven", kamAvtomat: true));
        Assert.NotNull(PaymentCompatibility.Prichina(PaymentCodes.NalozhenPlatezh, "sobstven", kamAvtomat: true));
    }

    [Fact]
    public void Nalozhen_platezh_kam_gishe_varvi()
    {
        Assert.True(PaymentCompatibility.Varvi(PaymentCodes.NalozhenPlatezh, "sobstven", kamAvtomat: false));
    }

    [Fact]
    public void Karta_kam_avtomat_varvi()
    {
        Assert.True(PaymentCompatibility.Varvi(PaymentCodes.Karta, ShippingCodes.DoAvtomat, kamAvtomat: true));
    }
}

public class ShopTimeHourTests
{
    [Theory]
    [InlineData("2027-01-12T13:59:00Z", 15)]  // зимно време, +2
    [InlineData("2027-01-12T14:00:00Z", 16)]
    [InlineData("2027-07-06T13:00:00Z", 16)]  // лятно време, +3
    [InlineData("2026-12-31T22:30:00Z", 0)]   // вече 1 януари в София
    public void Chasat_e_po_balgarsko_vreme(string moment, int chas)
    {
        var sega = DateTimeOffset.Parse(
            moment,
            System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.AssumeUniversal);

        Assert.Equal(chas, ShopTime.HourOf(sega));
    }
}
