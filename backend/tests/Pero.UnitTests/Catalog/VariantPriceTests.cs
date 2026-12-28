using Pero.Domain.Catalog;

namespace Pero.UnitTests.Catalog;

public class VariantPriceTests
{
    private static readonly DateTimeOffset Sega = new(2026, 12, 27, 11, 55, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Predi = Sega.AddDays(-2);
    private static readonly DateTimeOffset Sled = Sega.AddDays(2);

    [Fact]
    public void Deystvashtata_se_broi_do_kraya_si()
    {
        Assert.True(VariantPrice.IsOnSale(58.90m, Predi, Sled, Sega));
        Assert.Equal(Sled, VariantPrice.ActiveUntil(58.90m, Predi, Sled, Sega));
        Assert.Equal(Sled, VariantPrice.ActiveUntil(58.90m, null, Sled, Sega));
        Assert.Equal(58.90m, VariantPrice.Tekushta(65.45m, 58.90m, Predi, Sled, Sega));
    }

    /// <summary>Предстоящото намаление не е публично: краят му също не излиза.</summary>
    [Fact]
    public void Nasrochenata_ne_kazva_nishto()
    {
        Assert.False(VariantPrice.IsOnSale(58.90m, Sled, Sled.AddDays(5), Sega));
        Assert.Null(VariantPrice.ActiveUntil(58.90m, Sled, Sled.AddDays(5), Sega));
        Assert.Equal(65.45m, VariantPrice.Tekushta(65.45m, 58.90m, Sled, null, Sega));
    }

    [Fact]
    public void Izteklata_ne_se_broi()
    {
        Assert.False(VariantPrice.IsOnSale(58.90m, null, Predi, Sega));
        Assert.Null(VariantPrice.ActiveUntil(58.90m, null, Predi, Sega));
        Assert.Equal(65.45m, VariantPrice.Tekushta(65.45m, 58.90m, null, Predi, Sega));
    }

    [Fact]
    public void Bez_kray_vazhi_no_nyama_do_koga_da_se_broi()
    {
        Assert.True(VariantPrice.IsOnSale(58.90m, Predi, null, Sega));
        Assert.True(VariantPrice.IsOnSale(58.90m, null, null, Sega));
        Assert.Null(VariantPrice.ActiveUntil(58.90m, Predi, null, Sega));
    }

    [Fact]
    public void Bez_promocionalna_cena_nyama_promociya()
    {
        Assert.False(VariantPrice.IsOnSale(null, Predi, Sled, Sega));
        Assert.Null(VariantPrice.ActiveUntil(null, Predi, Sled, Sega));
        Assert.Equal(65.45m, VariantPrice.Tekushta(65.45m, null, Predi, Sled, Sega));
    }

    /// <summary>Двата крайни момента още са вътре, следващият тик вече не е.</summary>
    [Fact]
    public void Granicite_sa_vklyuchitelni()
    {
        Assert.True(VariantPrice.IsOnSale(58.90m, Sega, Sled, Sega));
        Assert.False(VariantPrice.IsOnSale(58.90m, Sega, Sled, Sega.AddTicks(-1)));
        Assert.Equal(Sled, VariantPrice.ActiveUntil(58.90m, Predi, Sled, Sled));
        Assert.Null(VariantPrice.ActiveUntil(58.90m, Predi, Sled, Sled.AddTicks(1)));
    }
}
