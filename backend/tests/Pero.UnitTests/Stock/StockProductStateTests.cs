using Pero.Domain.Catalog;
using Pero.Domain.Stock;

namespace Pero.UnitTests.Stock;

/// <summary>
/// Статусът на целия продукт (задача „Анализи → четири справки“, 2.5):
/// правилото, което беше частното `ProductService.Sastoyanie`, върху
/// наличността на вариантите му. Кутията „Наличност“ и „Вариации“ питат тук.
/// </summary>
public class StockProductStateTests
{
    private static StockFacts Sleden(int broy, int? prag = null) => new(true, broy, prag, StockStatus.InStock);

    private static StockFacts Nesleden(StockStatus status) => new(false, 0, null, status);

    [Fact]
    public void Bez_varianti_e_izcherpan() =>
        Assert.Equal(StockState.OutOfStock, StockAvailability.SastoyanieNaProdukta([]));

    [Fact]
    public void Nishto_ne_se_kupuva_e_izcherpan() =>
        Assert.Equal(
            StockState.OutOfStock,
            StockAvailability.SastoyanieNaProdukta([Sleden(0), Nesleden(StockStatus.OutOfStock)]));

    [Fact]
    public void Pod_praga_e_na_privarshvane() =>
        Assert.Equal(StockState.Low, StockAvailability.SastoyanieNaProdukta([Sleden(3, 5)]));

    [Fact]
    public void Nesleden_v_nalichnost_e_v_nalichnost() =>
        Assert.Equal(StockState.InStock, StockAvailability.SastoyanieNaProdukta([Nesleden(StockStatus.InStock)]));

    /// <summary>Един вариант под прага стига: продуктът е „на привършване“, и изчерпаният с праг.</summary>
    [Fact]
    public void Edin_variant_pod_praga_stiga()
    {
        Assert.Equal(StockState.Low, StockAvailability.SastoyanieNaProdukta([Sleden(10, 5), Sleden(2, 5)]));
        Assert.Equal(StockState.Low, StockAvailability.SastoyanieNaProdukta([Sleden(10, 5), Sleden(0, 5)]));
        Assert.Equal(StockState.InStock, StockAvailability.SastoyanieNaProdukta([Sleden(10, 5), Sleden(0)]));
    }

    /// <summary>С един вариант е същото като състоянието на варианта.</summary>
    [Theory]
    [InlineData(true, 0, 5, StockStatus.InStock)]
    [InlineData(true, 3, 5, StockStatus.InStock)]
    [InlineData(true, 6, 5, StockStatus.OutOfStock)]
    [InlineData(false, 0, null, StockStatus.InStock)]
    [InlineData(false, 9, null, StockStatus.OutOfStock)]
    public void S_edin_variant_e_kato_varianta(bool sledi, int broy, int? prag, StockStatus status)
    {
        var fakti = new StockFacts(sledi, broy, prag, status);

        Assert.Equal(StockAvailability.Sastoyanie(fakti), StockAvailability.SastoyanieNaProdukta([fakti]));
    }

    // --- Кои варианти се броят и бройката им — като кутията „Наличност“ ---------------

    [Fact]
    public void Edinstveniyat_variant_se_broi_i_izklyuchen() =>
        Assert.Equal(["а"], StockAvailability.Broeni(["а"], _ => false));

    [Fact]
    public void Ot_nyakolko_varianta_se_broyat_aktivnite()
    {
        Assert.Equal(["б"], StockAvailability.Broeni([("а", false), ("б", true)], variant => variant.Item2).Select(variant => variant.Item1));
        Assert.Empty(StockAvailability.Broeni([("а", false), ("б", false)], variant => variant.Item2));
    }

    [Fact]
    public void Broykata_e_sborat_na_sledenite() =>
        Assert.Equal((true, 8), StockAvailability.BroykaNaProdukta([Sleden(5), Sleden(3), Nesleden(StockStatus.InStock)]));

    [Fact]
    public void Bez_sleden_variant_ne_se_sledi() =>
        Assert.Equal((false, 0), StockAvailability.BroykaNaProdukta([Nesleden(StockStatus.InStock)]));

    /// <summary>Без броени варианти (няколко, всички изключени) — „следи се“ с нула, както кутията.</summary>
    [Fact]
    public void Bez_broeni_varianti_se_sledi_s_nula() =>
        Assert.Equal((true, 0), StockAvailability.BroykaNaProdukta([]));
}
