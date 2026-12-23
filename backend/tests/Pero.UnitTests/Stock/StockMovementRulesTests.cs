using Pero.Domain.Stock;

namespace Pero.UnitTests.Stock;

public class StockMovementRulesTests
{
    [Theory]
    [InlineData(StockMovementKind.Order, -1)]
    [InlineData(StockMovementKind.Writeoff, -1)]
    [InlineData(StockMovementKind.Cancel, 1)]
    [InlineData(StockMovementKind.Return, 1)]
    public void Znakat_idva_ot_vida(string vid, int ochakvan) =>
        Assert.Equal(ochakvan, StockMovementRules.Znak(vid));

    /// <summary>
    /// Корекцията е единственото движение, което може и нагоре, и надолу —
    /// затова знакът ѝ не идва от вида, а от самата нова наличност.
    /// </summary>
    [Fact]
    public void Korekciyata_nyama_sobstven_znak() =>
        Assert.Equal(0, StockMovementRules.Znak(StockMovementKind.Adjustment));

    [Fact]
    public void Porachkata_svalya_nalichnostta()
    {
        var izhod = StockMovementRules.Smetni(
            new DvizhenieFakti(StockMovementKind.Order, 3, 10, null));

        Assert.True(izhod.Valid);
        Assert.Equal(-3, izhod.Promyana);
        Assert.Equal(7, izhod.NalichnostSled);
    }

    [Fact]
    public void Otkazat_vrashta_nalichnostta()
    {
        var izhod = StockMovementRules.Smetni(
            new DvizhenieFakti(StockMovementKind.Cancel, 3, 7, null));

        Assert.True(izhod.Valid);
        Assert.Equal(3, izhod.Promyana);
        Assert.Equal(10, izhod.NalichnostSled);
    }

    /// <summary>
    /// Сборът на книгата трябва да дава наличността (критерий 2). Тук това се
    /// твърди направо: поръчка и отказ един след друг връщат изходното число.
    /// </summary>
    [Fact]
    public void Porachka_i_otkaz_se_unishtozhavat()
    {
        var sled = StockMovementRules
            .Smetni(new DvizhenieFakti(StockMovementKind.Order, 4, 12, null))
            .NalichnostSled;

        var nakraya = StockMovementRules
            .Smetni(new DvizhenieFakti(StockMovementKind.Cancel, 4, sled, null))
            .NalichnostSled;

        Assert.Equal(12, nakraya);
    }

    [Fact]
    public void Nalichnostta_ne_pada_pod_nulata()
    {
        var izhod = StockMovementRules.Smetni(
            new DvizhenieFakti(StockMovementKind.Order, 5, 2, null));

        Assert.False(izhod.Valid);
        Assert.Equal("stock.negative_result", izhod.Kod);

        // Съобщението казва КОЛКО има и КОЛКО се иска — иначе човекът трябва
        // да отвори друг екран, за да разбере с колко да намали.
        Assert.Contains("2", izhod.Saobshtenie, StringComparison.Ordinal);
        Assert.Contains("5", izhod.Saobshtenie, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public void Kolichestvoto_e_polozhitelno(int kolichestvo)
    {
        var izhod = StockMovementRules.Smetni(
            new DvizhenieFakti(StockMovementKind.Order, kolichestvo, 10, null));

        Assert.False(izhod.Valid);
        Assert.Equal("stock.zero_quantity", izhod.Kod);
    }

    [Fact]
    public void Nepoznat_vid_se_otkazva()
    {
        var izhod = StockMovementRules.Smetni(new DvizhenieFakti("Izmisleno", 1, 10, null));

        Assert.False(izhod.Valid);
        Assert.Equal("stock.unknown_kind", izhod.Kod);
    }

    /// <summary>
    /// Корекцията и отписването искат причина; останалите три носят поръчка,
    /// която обяснява всичко.
    /// </summary>
    [Theory]
    [InlineData(StockMovementKind.Adjustment, true)]
    [InlineData(StockMovementKind.Writeoff, true)]
    [InlineData(StockMovementKind.Order, false)]
    [InlineData(StockMovementKind.Cancel, false)]
    [InlineData(StockMovementKind.Return, false)]
    public void Samo_rachnite_dvizheniya_iskat_prichina(string vid, bool iska) =>
        Assert.Equal(iska, StockMovementRules.IskaPrichina(vid));

    [Fact]
    public void Otpisvane_bez_prichina_se_otkazva()
    {
        var izhod = StockMovementRules.Smetni(
            new DvizhenieFakti(StockMovementKind.Writeoff, 1, 10, "   "));

        Assert.False(izhod.Valid);
        Assert.Equal("stock.reason_required", izhod.Kod);
    }

    [Fact]
    public void Porachka_bez_prichina_minava()
    {
        var izhod = StockMovementRules.Smetni(
            new DvizhenieFakti(StockMovementKind.Order, 1, 10, null));

        Assert.True(izhod.Valid);
    }

    // --- Корекцията ----------------------------------------------------------

    [Fact]
    public void Korekciyata_priema_ZHELANATA_nalichnost()
    {
        var izhod = StockMovementRules.SmetniKorekciya(10, 7, "преброяване");

        Assert.True(izhod.Valid);
        Assert.Equal(-3, izhod.Promyana);
        Assert.Equal(7, izhod.NalichnostSled);
    }

    [Fact]
    public void Korekciyata_mozhe_i_nagore()
    {
        var izhod = StockMovementRules.SmetniKorekciya(2, 9, "намерена кутия");

        Assert.True(izhod.Valid);
        Assert.Equal(7, izhod.Promyana);
        Assert.Equal(9, izhod.NalichnostSled);
    }

    [Fact]
    public void Korekciya_kam_sashtoto_chislo_se_otkazva()
    {
        var izhod = StockMovementRules.SmetniKorekciya(5, 5, "преброяване");

        Assert.False(izhod.Valid);
        Assert.Equal("stock.zero_quantity", izhod.Kod);
    }

    [Fact]
    public void Korekciya_kam_otricatelno_se_otkazva()
    {
        var izhod = StockMovementRules.SmetniKorekciya(5, -1, "преброяване");

        Assert.False(izhod.Valid);
        Assert.Equal("stock.negative_result", izhod.Kod);
    }

    [Fact]
    public void Korekciya_bez_prichina_se_otkazva()
    {
        var izhod = StockMovementRules.SmetniKorekciya(5, 3, null);

        Assert.False(izhod.Valid);
        Assert.Equal("stock.reason_required", izhod.Kod);
    }

    /// <summary>
    /// Проверката за причина иде ПРЕДИ тази за нулева промяна: човек, който е
    /// въвел същото число, но без причина, трябва да види и двете бележки —
    /// а по-важната е, че причината липсва.
    /// </summary>
    [Fact]
    public void Prichinata_se_proveryava_predi_promyanata()
    {
        var izhod = StockMovementRules.SmetniKorekciya(5, 5, null);

        Assert.Equal("stock.reason_required", izhod.Kod);
    }
}
