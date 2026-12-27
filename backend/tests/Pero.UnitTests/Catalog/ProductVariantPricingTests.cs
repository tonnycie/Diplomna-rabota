using Pero.Domain.Catalog;

namespace Pero.UnitTests.Catalog;

public class ProductVariantPricingTests
{
    private static readonly DateTimeOffset Nachalo = new(2026, 12, 27, 11, 55, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Kray = new(2026, 12, 31, 21, 59, 59, TimeSpan.Zero);

    private static ProductVariant Variant() => new()
    {
        Id = Guid.CreateVersion7(),
        Price = 65.45m,
        SalePrice = 58.90m,
        SaleStartsAt = Nachalo,
        SaleEndsAt = Kray,
        Stock = 7,
        Sku = "ROL-1",
    };

    [Fact]
    public void Sashtoto_ne_e_promyana()
    {
        var variant = Variant();

        Assert.False(variant.SetPricing(65.45m, 58.90m, new SalePeriod(Nachalo, Kray)));
        Assert.False(variant.SetPricing(65.450m, 58.9m, new SalePeriod(Nachalo, Kray)));
    }

    public static TheoryData<decimal, decimal?, DateTimeOffset?, DateTimeOffset?> Promeni => new()
    {
        { 70m, 58.90m, Nachalo, Kray },
        { 65.45m, 60m, Nachalo, Kray },
        { 65.45m, null, Nachalo, Kray },
        { 65.45m, 58.90m, Nachalo.AddDays(1), Kray },
        { 65.45m, 58.90m, null, Kray },
        { 65.45m, 58.90m, Nachalo, Kray.AddDays(5) },
        { 65.45m, 58.90m, Nachalo, null },
        { 80m, null, null, null },
    };

    [Theory]
    [MemberData(nameof(Promeni))]
    public void Vsyako_pole_e_promyana_i_chetirite_se_zapisvat(
        decimal cena, decimal? promo, DateTimeOffset? ot, DateTimeOffset? do_)
    {
        var variant = Variant();

        Assert.True(variant.SetPricing(cena, promo, new SalePeriod(ot, do_)));

        Assert.Equal(cena, variant.Price);
        Assert.Equal(promo, variant.SalePrice);
        Assert.Equal(ot, variant.SaleStartsAt);
        Assert.Equal(do_, variant.SaleEndsAt);

        // Друго не се пипа.
        Assert.Equal(7, variant.Stock);
        Assert.Equal("ROL-1", variant.Sku);
    }

    [Fact]
    public void Redat_v_istoriyata_nosi_i_perioda()
    {
        var variant = Variant();
        var koy = Guid.NewGuid();

        var red = ProductPriceHistory.Of(variant, Nachalo, koy);

        Assert.NotEqual(Guid.Empty, red.Id);
        Assert.Equal(variant.Id, red.ProductVariantId);
        Assert.Equal(65.45m, red.Price);
        Assert.Equal(58.90m, red.SalePrice);
        Assert.Equal(Nachalo, red.SaleStartsAt);
        Assert.Equal(Kray, red.SaleEndsAt);
        Assert.Equal(Nachalo, red.ChangedAt);
        Assert.Equal(koy, red.ChangedByUserId);
        Assert.Null(ProductPriceHistory.Of(variant, Nachalo, null).ChangedByUserId);
    }
}
