using Pero.Domain.Catalog;

namespace Pero.UnitTests.Catalog;

/// <summary>
/// Правилата на бъндъла (Р218, Р219): целият процент 0–100, таванът на
/// състава и „публикуваният иска поне един продукт“.
///
/// Предметът са ГРАНИЦИТЕ: 0 и 100 са валидни, −1 и 101 не са, десетият
/// продукт влиза, единайсетият не. Правилото живее на три места — формата,
/// валидаторът и услугата — и границата, сбъркана само на едното, се вижда
/// чак когато собственикът напише „100“.
/// </summary>
public class BundleRulesTests
{
    // --- Процентът ----------------------------------------------------------

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(50)]
    [InlineData(100)]
    public void Procent_v_granicite_minava(int procent)
    {
        Assert.True(BundleRules.ValidenProcent(procent));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(101)]
    [InlineData(int.MinValue)]
    [InlineData(int.MaxValue)]
    public void Procent_izvan_granicite_se_otkazva(int procent)
    {
        Assert.False(BundleRules.ValidenProcent(procent));
    }

    // --- Таванът на състава -------------------------------------------------

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(10)]
    public void Sastav_do_tavana_minava(int broy)
    {
        Assert.True(BundleRules.VPredelaNaSastava(broy));
    }

    [Fact]
    public void Edinadeseti_produkt_se_otkazva()
    {
        Assert.False(BundleRules.VPredelaNaSastava(CatalogLimits.ProduktiVBandal + 1));
    }

    [Fact]
    public void Tavanat_e_tozi_ot_CatalogLimits()
    {
        // Числото се проверява нарочно: „до 10 продукта“ е одобрено от
        // собственика (Р219) и смяна на константата трябва да се види тук.
        Assert.Equal(10, CatalogLimits.ProduktiVBandal);
    }

    // --- Публикуването ------------------------------------------------------

    [Fact]
    public void Prazen_publikuvan_se_otkazva()
    {
        Assert.False(BundleRules.MozheDaBadePublikuvan(0));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(10)]
    public void Publikuvan_s_produkti_minava(int broy)
    {
        Assert.True(BundleRules.MozheDaBadePublikuvan(broy));
    }

    // --- Състоянията --------------------------------------------------------

    [Fact]
    public void Sastoyaniyata_sa_tochno_dve()
    {
        // Чернова и публикуван, без кошче (Р218): изтриването е окончателно.
        Assert.Equal([BundleStatus.Draft, BundleStatus.Published], BundleStatus.Vsichki);
    }
}
