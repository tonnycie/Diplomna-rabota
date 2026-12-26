using Pero.Domain.Catalog;

namespace Pero.UnitTests.Catalog;

/// <summary>
/// Кога адресът на продукт казва „беше тук и е свален“ (410), а не „няма
/// такъв адрес“ (404) — Р41, Р79, Р173 и Р178.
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
    public void S_data_na_publikuvane(ProductStatus sastoyanie, bool svalen)
    {
        Assert.Equal(svalen, ProductStatusRules.IsWithdrawn(sastoyanie, Publikuvan));
    }

    /// <summary>
    /// Скритият е свален и без дата: така е отговарял и преди кошчето. В
    /// кошчето и при изчерпаните без дата е чернова, която никой отвън не е
    /// виждал.
    /// </summary>
    [Theory]
    [InlineData(ProductStatus.Draft, false)]
    [InlineData(ProductStatus.Published, false)]
    [InlineData(ProductStatus.Hidden, true)]
    [InlineData(ProductStatus.Trashed, false)]
    [InlineData(ProductStatus.Discontinued, false)]
    public void Bez_data_na_publikuvane(ProductStatus sastoyanie, bool svalen)
    {
        Assert.Equal(svalen, ProductStatusRules.IsWithdrawn(sastoyanie, null));
    }
}
