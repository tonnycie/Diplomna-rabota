using Pero.Domain.Common;

namespace Pero.UnitTests.Common;

/// <summary>Българският ден като два момента в UTC (Р202).</summary>
public class ShopTimeTests
{
    [Theory]
    [InlineData("2026-12-31", "2026-12-30T22:00:00Z", "2026-12-31T21:59:59Z")]
    [InlineData("2027-07-20", "2027-07-19T21:00:00Z", "2027-07-20T20:59:59Z")]
    // Часовникът се мести напред: денят е с 23 часа.
    [InlineData("2027-03-28", "2027-03-27T22:00:00Z", "2027-03-28T20:59:59Z")]
    // Часовникът се връща назад: денят е с 25 часа.
    [InlineData("2027-10-31", "2027-10-30T21:00:00Z", "2027-10-31T21:59:59Z")]
    public void Denyat_zapochva_i_svarshva_po_balgarsko_vreme(
        string den, string nachalo, string kray)
    {
        var data = DateOnly.Parse(den);

        Assert.Equal(DateTimeOffset.Parse(nachalo), ShopTime.StartOfDay(data));
        Assert.Equal(DateTimeOffset.Parse(kray), ShopTime.EndOfDay(data));
    }

    [Theory]
    [InlineData("2027-01-09T21:59:59Z", "2027-01-09")]
    [InlineData("2027-01-09T22:00:00Z", "2027-01-10")]
    [InlineData("2027-01-10T21:59:59Z", "2027-01-10")]
    [InlineData("2027-01-10T22:00:00Z", "2027-01-11")]
    [InlineData("2027-07-19T21:00:00Z", "2027-07-20")]
    public void Denyat_na_momenta_e_balgarskiyat(string moment, string den) =>
        Assert.Equal(DateOnly.Parse(den), ShopTime.DateOf(DateTimeOffset.Parse(moment)));

    [Fact]
    public void Dvata_kraya_sa_ot_sashtiya_den()
    {
        for (var den = new DateOnly(2027, 1, 1); den.Year == 2027; den = den.AddDays(1))
        {
            Assert.Equal(den, ShopTime.DateOf(ShopTime.StartOfDay(den)));
            Assert.Equal(den, ShopTime.DateOf(ShopTime.EndOfDay(den)));
        }
    }
}
