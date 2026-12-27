using Pero.Domain.Catalog;

namespace Pero.UnitTests.Catalog;

/// <summary>Р210: баркодът се проверява с контролната цифра.</summary>
public class GtinTests
{
    [Theory]
    [InlineData("3501179480541")]
    [InlineData("4006381333931")]
    [InlineData("036000291452")]
    [InlineData("96385074")]
    [InlineData("9780306406157")]
    [InlineData("10012345678902")]
    public void Vernite_minavat(string gtin) => Assert.Equal(GtinCheck.Ok, Gtin.Proveri(gtin));

    [Fact]
    public void Greshna_kontrolna_cifra() =>
        Assert.Equal(GtinCheck.CheckDigit, Gtin.Proveri("3501179480542"));

    /// <summary>Всяка друга последна цифра е грешка, не само съседната.</summary>
    [Fact]
    public void Samo_edna_posledna_cifra_e_vyarna()
    {
        var verni = Enumerable.Range(0, 10)
            .Where(cifra => Gtin.Proveri($"350117948054{cifra}") == GtinCheck.Ok);

        Assert.Equal([1], verni);
    }

    [Theory]
    [InlineData("123")]
    [InlineData("123456789")]
    [InlineData("0306406152")]
    [InlineData("123456789012345")]
    [InlineData("35011794805A1")]
    [InlineData("٣٥٠١١٧٩٤٨٠٥٤١")]
    public void Drugata_dalzhina_i_bukvite_se_otkazvat(string gtin) =>
        Assert.Equal(GtinCheck.Length, Gtin.Proveri(gtin));

    [Theory]
    [InlineData("978-0-306-40615-7", "9780306406157")]
    [InlineData(" 3 501179 480541 ", "3501179480541")]
    [InlineData("978–0–306–40615–7", "9780306406157")]
    [InlineData("3501179480541", "3501179480541")]
    [InlineData("", null)]
    [InlineData("  - ", null)]
    [InlineData(null, null)]
    public void Intervalite_i_tiretata_se_mahat(string? napisano, string? ochakvano) =>
        Assert.Equal(ochakvano, Gtin.Izchisti(napisano));
}
