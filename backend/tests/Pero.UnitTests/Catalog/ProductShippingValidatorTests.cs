using System.Globalization;
using Pero.Application.Catalog;

namespace Pero.UnitTests.Catalog;

/// <summary>
/// Границите на теглото и размерите (Р214). Сървърът не закръгля тихо: втори знак
/// след запетаята е отказ, защото `decimal(6,1)` би сменила числото мълчаливо.
/// </summary>
public class ProductShippingValidatorTests
{
    private const string Teglo = "Теглото е в грамове, цяло число от 1 до 999 999.";

    private const string Razmer =
        "Размерът е в сантиметри, от 0,1 до 999,9, с до един знак след запетаята.";

    private readonly ProductUpdateRequestValidator _validator = new();

    [Theory]
    [InlineData(null)]
    [InlineData("1")]
    [InlineData("27")]
    [InlineData("27.0")]
    [InlineData("999999")]
    public void Vyarno_teglo_minava(string? teglo) =>
        Assert.Empty(Greshki(new ProductShippingRequest(Chislo(teglo), null, null, null)));

    [Theory]
    [InlineData("0")]
    [InlineData("-2")]
    [InlineData("0.5")]
    [InlineData("3.5")]
    [InlineData("999999.5")]
    [InlineData("1000000")]
    [InlineData("79228162514264337593543950335")]
    public void Greshno_teglo_ne_minava(string teglo) =>
        Assert.Equal(
            [("WeightGrams", Teglo)],
            Greshki(new ProductShippingRequest(Chislo(teglo), null, null, null)));

    [Theory]
    [InlineData(null)]
    [InlineData("0.1")]
    [InlineData("16.5")]
    [InlineData("16.50")]
    [InlineData("7")]
    [InlineData("999.9")]
    public void Veren_razmer_minava(string? razmer) =>
        Assert.Empty(Greshki(new ProductShippingRequest(
            null, Chislo(razmer), Chislo(razmer), Chislo(razmer))));

    /// <summary>Всяко от трите полета отговаря само за себе си.</summary>
    [Theory]
    [InlineData("0")]
    [InlineData("0.05")]
    [InlineData("-4")]
    [InlineData("16.55")]
    [InlineData("999.91")]
    [InlineData("1000")]
    public void Greshen_razmer_se_kazva_pri_svoeto_pole(string razmer)
    {
        var greshen = Chislo(razmer);

        Assert.Equal(
            [("LengthCm", Razmer)], Greshki(new ProductShippingRequest(27, greshen, 7m, 4m)));
        Assert.Equal(
            [("WidthCm", Razmer)], Greshki(new ProductShippingRequest(27, 7m, greshen, 4m)));
        Assert.Equal(
            [("HeightCm", Razmer)], Greshki(new ProductShippingRequest(27, 7m, 4m, greshen)));
    }

    [Fact]
    public void Bez_dostavka_nyama_kakvo_da_se_proveryava() => Assert.Empty(Greshki(null));

    private static decimal? Chislo(string? tekst) =>
        tekst is null ? null : decimal.Parse(tekst, CultureInfo.InvariantCulture);

    private (string, string)[] Greshki(ProductShippingRequest? dostavka)
    {
        var zayavka = new ProductUpdateRequest(
            "Писалка", null, "Instrument", Guid.NewGuid(), Guid.NewGuid(), null, null, null, null,
            null, null, null, null, null, null, false, null, null, null, null, null,
            Shipping: dostavka);

        return [.. _validator.Validate(zayavka).Errors
            .Select(greshka => (greshka.PropertyName, greshka.ErrorMessage))];
    }
}
