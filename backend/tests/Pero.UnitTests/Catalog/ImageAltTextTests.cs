using Pero.Domain.Catalog;

namespace Pero.UnitTests.Catalog;

/// <summary>Кой алтернативен текст се показва в магазина (Р191).</summary>
public class ImageAltTextTests
{
    [Theory]
    [InlineData("Своят", "От библиотеката", "Своят")]
    [InlineData("Своят", null, "Своят")]
    [InlineData(null, "От библиотеката", "От библиотеката")]
    [InlineData("", "От библиотеката", "От библиотеката")]
    // Само интервали е празно: иначе екранният четец би прочел тишина.
    [InlineData("   ", "От библиотеката", "От библиотеката")]
    [InlineData(null, null, null)]
    [InlineData("  ", " \t ", null)]
    public void Svoyat_tekst_e_s_predimstvo(string? svoy, string? otBibliotekata, string? pokazan)
    {
        Assert.Equal(pokazan, ImageAltText.Za(svoy, otBibliotekata));
    }
}
