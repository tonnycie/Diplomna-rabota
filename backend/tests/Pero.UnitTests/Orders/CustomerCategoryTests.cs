using Pero.Domain.Orders;

namespace Pero.UnitTests.Orders;

/// <summary>
/// Праговете на категоризацията (Р234): 1 → нов, 2–4 → връщащ се, ≥5 →
/// редовен. Тестовете са точно по границите, защото грешка в правилото се
/// вижда само там.
/// </summary>
public class CustomerCategoryTests
{
    [Theory]
    [InlineData(0, CustomerCategory.New)]
    [InlineData(1, CustomerCategory.New)]
    [InlineData(2, CustomerCategory.Returning)]
    [InlineData(4, CustomerCategory.Returning)]
    [InlineData(5, CustomerCategory.Regular)]
    [InlineData(100, CustomerCategory.Regular)]
    public void Granicite_na_kategoriite(int broy, string ochakvana) =>
        Assert.Equal(ochakvana, CustomerCategory.Ot(broy));
}
