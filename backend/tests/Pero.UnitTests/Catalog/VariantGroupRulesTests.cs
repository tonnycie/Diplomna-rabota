using Pero.Domain.Catalog;

namespace Pero.UnitTests.Catalog;

/// <summary>
/// Правилата на групата вариации (Р222): списъкът съдържа самия продукт,
/// без дубли, до тавана; групата е жива с два и повече члена.
///
/// Предметът са ГРАНИЦИТЕ: 20 влиза и 21 не, един член разпуска и два
/// държат. Правилото живее на две места — валидаторът и услугата — и
/// границата, сбъркана само на едното, се вижда чак при собственика.
/// </summary>
public class VariantGroupRulesTests
{
    private static readonly Guid Produkt = Guid.CreateVersion7();

    private static List<Guid> Spisak(int broy, bool sasSamiya = true)
    {
        var spisak = new List<Guid>();
        if (sasSamiya)
        {
            spisak.Add(Produkt);
        }

        while (spisak.Count < broy)
        {
            spisak.Add(Guid.CreateVersion7());
        }

        return spisak;
    }

    // --- Самият продукт -----------------------------------------------------

    [Fact]
    public void Prazen_spisak_ne_sadarzha_samiya_produkt()
    {
        Assert.False(VariantGroupRules.SadarzhaSamiyaProdukt([], Produkt));
    }

    [Fact]
    public void Spisak_bez_samiya_produkt_se_otkazva()
    {
        Assert.False(VariantGroupRules.SadarzhaSamiyaProdukt(Spisak(3, sasSamiya: false), Produkt));
    }

    [Fact]
    public void Spisak_sas_samiya_produkt_minava()
    {
        Assert.True(VariantGroupRules.SadarzhaSamiyaProdukt(Spisak(3), Produkt));
        Assert.True(VariantGroupRules.SadarzhaSamiyaProdukt([Produkt], Produkt));
    }

    // --- Дублите --------------------------------------------------------------

    [Fact]
    public void Dubal_se_hvashta()
    {
        var spisak = Spisak(3);
        spisak.Add(spisak[1]);

        Assert.False(VariantGroupRules.BezDubli(spisak));
    }

    [Fact]
    public void Spisak_bez_dubli_minava()
    {
        Assert.True(VariantGroupRules.BezDubli([]));
        Assert.True(VariantGroupRules.BezDubli(Spisak(5)));
    }

    // --- Таванът ---------------------------------------------------------------

    [Fact]
    public void Dvadeset_produkta_vlizat()
    {
        Assert.True(VariantGroupRules.VPredelaNaGrupata(20));
    }

    [Fact]
    public void Dvadeset_i_parvi_se_otkazva()
    {
        Assert.False(VariantGroupRules.VPredelaNaGrupata(CatalogLimits.ProduktiVGrupaVariacii + 1));
    }

    [Fact]
    public void Tavanat_e_tozi_ot_CatalogLimits()
    {
        // Числото се проверява нарочно: „до 20 продукта в група“ е решението
        // Р222 и смяна на константата трябва да се види тук.
        Assert.Equal(20, CatalogLimits.ProduktiVGrupaVariacii);
    }

    // --- Живата група -----------------------------------------------------------

    [Fact]
    public void Grupa_s_edin_chlen_ne_e_zhiva()
    {
        // Остане ли един, услугата разпуска групата в същата транзакция (Р222).
        Assert.False(VariantGroupRules.ZhivaGrupa(1));
        Assert.False(VariantGroupRules.ZhivaGrupa(0));
    }

    [Fact]
    public void Grupa_s_dva_chlena_e_zhiva()
    {
        Assert.True(VariantGroupRules.ZhivaGrupa(2));
        Assert.True(VariantGroupRules.ZhivaGrupa(CatalogLimits.ProduktiVGrupaVariacii));
    }
}
