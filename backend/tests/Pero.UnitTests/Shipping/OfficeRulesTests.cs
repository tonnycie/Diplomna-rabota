using Pero.Domain.Shipping;

namespace Pero.UnitTests.Shipping;

public class OfficeRulesTests
{
    [Theory]
    [InlineData(ShippingCodes.DoAvtomat, true)]
    [InlineData(ShippingCodes.DoOfis, false)]
    public void Vgradenite_kodove_iskat_vid_obekt(string kod, bool avtomat)
    {
        Assert.Equal(avtomat, OfficeRules.IskaAvtomat(kod));
    }

    [Theory]
    [InlineData(ShippingCodes.DoAdres)]
    [InlineData("sobstven-kurier")]
    public void Drug_kod_nyama_pravilo_za_vida(string kod)
    {
        Assert.Null(OfficeRules.IskaAvtomat(kod));
    }

    [Theory]
    [InlineData(ShippingCodes.DoOfis, true)]
    [InlineData(ShippingCodes.DoAvtomat, true)]
    [InlineData(ShippingCodes.DoAdres, false)]
    public void Vgradenite_kodove_iskat_ili_ne_ofis(string kod, bool iska)
    {
        Assert.Equal(iska, OfficeRules.IskaOfis(kod));
    }

    [Fact]
    public void Sobstven_kod_reshava_sam_dali_iska_ofis()
    {
        Assert.Null(OfficeRules.IskaOfis("sobstven-kurier"));
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Do_ofis_priema_samo_gishe(bool avtomat, bool podhozhda)
    {
        Assert.Equal(podhozhda, OfficeRules.Podhozhda(ShippingCodes.DoOfis, null, "Спиди", avtomat));
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void Do_avtomat_priema_samo_avtomat(bool avtomat, bool podhozhda)
    {
        Assert.Equal(podhozhda, OfficeRules.Podhozhda(ShippingCodes.DoAvtomat, null, "Еконт", avtomat));
    }

    [Fact]
    public void Metod_s_prevozvach_ne_priema_chuzhd_ofis()
    {
        Assert.False(OfficeRules.Podhozhda(ShippingCodes.DoAvtomat, "Еконт", "Спиди", avtomat: true));
    }

    /// <summary>„еконт“ и „Еконт “ са един куриер: превозвачът е написан на ръка.</summary>
    [Theory]
    [InlineData("еконт")]
    [InlineData("Еконт ")]
    [InlineData(" ЕКОНТ")]
    public void Prevozvachat_se_sravnyava_bez_registar_i_krayni_intervali(string prevozvach)
    {
        Assert.True(OfficeRules.Podhozhda(ShippingCodes.DoAvtomat, prevozvach, "Еконт", avtomat: true));
    }

    /// <summary>Собствен метод без превозвач приема и двата вида, на всеки куриер.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Sobstven_metod_bez_prevozvach_priema_vsichko(bool avtomat)
    {
        Assert.True(OfficeRules.Podhozhda("sobstven-kurier", null, "Спиди", avtomat));
    }
}
