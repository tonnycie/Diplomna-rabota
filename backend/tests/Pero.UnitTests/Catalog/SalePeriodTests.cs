using Pero.Domain.Catalog;

namespace Pero.UnitTests.Catalog;

/// <summary>Датите от панела → моментите в базата: таблица А от договора (Р202).</summary>
public class SalePeriodTests
{
    // 27.12.2026, 13:55 българско време.
    private static readonly DateTimeOffset Zapis = Moment("2026-12-27T11:55:00Z")!.Value;

    [Theory]
    [InlineData(null, "2026-12-31", "2026-12-27T11:55:00Z", "2026-12-31T21:59:59Z")]
    [InlineData("2027-01-10", "2027-01-20", "2027-01-09T22:00:00Z", "2027-01-20T21:59:59Z")]
    [InlineData("2027-01-10", null, "2027-01-09T22:00:00Z", null)]
    [InlineData(null, null, null, null)]
    [InlineData("2027-07-20", "2027-07-20", "2027-07-19T21:00:00Z", "2027-07-20T20:59:59Z")]
    [InlineData("2027-03-28", "2027-03-28", "2027-03-27T22:00:00Z", "2027-03-28T20:59:59Z")]
    [InlineData("2027-10-31", "2027-10-31", "2027-10-30T21:00:00Z", "2027-10-31T21:59:59Z")]
    public void Datite_stavat_momenti(string? ot, string? do_, string? nachalo, string? kray)
    {
        var period = SalePeriod.FromDates(Data(ot), Data(do_), default, Zapis);

        Assert.Equal(new SalePeriod(Moment(nachalo), Moment(kray)), period);
    }

    /// <summary>
    /// Промоция, пусната в 13:55, не бива при следващия запис да се окаже
    /// започнала в 00:00: тогава цената още не е съществувала.
    /// </summary>
    [Fact]
    public void Nesmenenata_data_pazi_zapisaniya_moment()
    {
        var zapisan = SalePeriod.FromDates(null, new DateOnly(2026, 12, 31), default, Zapis);

        var vtori = SalePeriod.FromDates(
            new DateOnly(2026, 12, 27), new DateOnly(2026, 12, 31), zapisan, Zapis.AddHours(3));

        Assert.Equal(zapisan, vtori);
    }

    [Fact]
    public void Smenyata_se_samo_na_smenenata_data()
    {
        var zapisan = SalePeriod.FromDates(null, new DateOnly(2026, 12, 31), default, Zapis);

        var udalzhen = SalePeriod.FromDates(
            new DateOnly(2026, 12, 27), new DateOnly(2027, 1, 5), zapisan, Zapis.AddDays(3));

        Assert.Equal(
            new SalePeriod(Zapis, Moment("2027-01-05T21:59:59Z")), udalzhen);

        var premesten = SalePeriod.FromDates(
            new DateOnly(2026, 12, 28), new DateOnly(2026, 12, 31), zapisan, Zapis);

        Assert.Equal(
            new SalePeriod(Moment("2026-12-27T22:00:00Z"), zapisan.EndsAt), premesten);
    }

    /// <summary>Изчистеното „От“ при останал край значи „от сега“, не „от стария момент“.</summary>
    [Fact]
    public void Izchistenoto_nachalo_zapochva_ot_zapisa()
    {
        var zapisan = new SalePeriod(Zapis, Moment("2026-12-31T21:59:59Z"));
        var posle = Zapis.AddDays(1);

        Assert.Equal(
            new SalePeriod(posle, zapisan.EndsAt),
            SalePeriod.FromDates(null, new DateOnly(2026, 12, 31), zapisan, posle));

        Assert.Equal(default, SalePeriod.FromDates(null, null, zapisan, posle));
    }

    private static DateOnly? Data(string? tekst) =>
        tekst is null ? null : DateOnly.Parse(tekst);

    private static DateTimeOffset? Moment(string? tekst) =>
        tekst is null ? null : DateTimeOffset.Parse(tekst);
}
