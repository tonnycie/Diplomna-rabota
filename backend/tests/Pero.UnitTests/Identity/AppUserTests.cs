using Pero.Domain.Identity;

namespace Pero.UnitTests.Identity;

public class AppUserTests
{
    [Theory]
    [InlineData("Иван", "Петров", "Иван Петров")]
    [InlineData("Иван", null, "Иван")]
    [InlineData(null, "Петров", "Петров")]
    [InlineData(null, null, "")]
    [InlineData("   ", "Петров", "Петров")]
    [InlineData("Иван", "   ", "Иван")]
    public void FullName_slepva_samo_popalnenite_chasti(
        string? firstName,
        string? lastName,
        string ochakvano)
    {
        var user = new AppUser { FirstName = firstName, LastName = lastName };

        // Без филтъра за празни части „Иван“ без фамилия би станал „Иван “
        // с увиснал празен знак — видим в таблицата на панела.
        Assert.Equal(ochakvano, user.FullName);
    }

    [Fact]
    public void Nov_potrebitel_e_aktiven_po_podrazbirane()
    {
        // Обратното значи всеки нов потребител да се създава изключен и
        // някой да помни да го включи.
        Assert.True(new AppUser().IsActive);
    }

    [Fact]
    public void Nov_potrebitel_ima_prazna_kolekciya_tokeni()
    {
        // Не null — иначе всяко добавяне на токен иска проверка преди себе си.
        Assert.Empty(new AppUser().RefreshTokens);
    }
}