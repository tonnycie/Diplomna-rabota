using Pero.Domain.Catalog;

namespace Pero.UnitTests.Catalog;

/// <summary>
/// Кога адресът на продукт казва „беше тук и е свален“ (410), а не „няма
/// такъв адрес“ (404) — Р41, Р79, Р173, Р178 и Р224.
/// </summary>
public class ProductStatusRulesTests
{
    private static readonly DateTimeOffset Publikuvan =
        new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(ProductStatus.Draft, false)]
    [InlineData(ProductStatus.Published, false)]
    [InlineData(ProductStatus.Hidden, true)]
    [InlineData(ProductStatus.Trashed, true)]
    [InlineData(ProductStatus.Discontinued, true)]
    [InlineData(ProductStatus.PendingReview, true)]
    [InlineData(ProductStatus.Scheduled, true)]
    public void S_data_na_publikuvane(ProductStatus sastoyanie, bool svalen)
    {
        Assert.Equal(svalen, ProductStatusRules.IsWithdrawn(sastoyanie, Publikuvan));
    }

    /// <summary>
    /// Скритият е свален и без дата: така е отговарял и преди кошчето. В
    /// кошчето, при изчерпаните, очакващите преглед и насрочените без дата е
    /// чернова, която никой отвън не е виждал.
    /// </summary>
    [Theory]
    [InlineData(ProductStatus.Draft, false)]
    [InlineData(ProductStatus.Published, false)]
    [InlineData(ProductStatus.Hidden, true)]
    [InlineData(ProductStatus.Trashed, false)]
    [InlineData(ProductStatus.Discontinued, false)]
    [InlineData(ProductStatus.PendingReview, false)]
    [InlineData(ProductStatus.Scheduled, false)]
    public void Bez_data_na_publikuvane(ProductStatus sastoyanie, bool svalen)
    {
        Assert.Equal(svalen, ProductStatusRules.IsWithdrawn(sastoyanie, null));
    }

    /// <summary>
    /// Дневникът пише числото на състоянието (Д16): новите стойности влизат
    /// само НАЙ-ОТЗАД. Разместят ли се числата, старите редове сменят смисъла
    /// си тихо — този тест го хваща още при билда.
    /// </summary>
    [Fact]
    public void Novite_sastoyaniya_sa_nay_otzad()
    {
        Assert.Equal(5, (int)ProductStatus.PendingReview);
        Assert.Equal(6, (int)ProductStatus.Scheduled);
        Assert.Equal(
            [0, 1, 2, 3, 4, 5, 6],
            Enum.GetValues<ProductStatus>().Select(sastoyanie => (int)sastoyanie));
    }
}
