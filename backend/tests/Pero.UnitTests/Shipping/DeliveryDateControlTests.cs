using System.Globalization;
using Pero.Domain.Shipping;

namespace Pero.UnitTests.Shipping;

/// <summary>
/// Контролните дати от задача „Доставка“ (решения 6 и 7): моментът е в UTC,
/// а часът на приключване и денят са по българско време; преместените почивни
/// дни се броят.
/// </summary>
public class DeliveryDateControlTests
{
    private const int ChasNaPriklyuchvane = 16;

    [Theory]
    // Зимно време (+2): 13:59 UTC е 15:59 в София, 14:00 UTC вече е 16:00.
    [InlineData("2027-01-12T13:59:00Z", 1, "2027-01-13")]
    [InlineData("2027-01-12T14:00:00Z", 1, "2027-01-14")]
    // Лятно време (+3): границата е час по-рано по UTC.
    [InlineData("2027-07-06T12:59:00Z", 1, "2027-07-07")]
    [InlineData("2027-07-06T13:00:00Z", 1, "2027-07-08")]
    // 16:00 в София на 30 декември: тръгва на 31-ви, а 1–3 януари са неработни.
    [InlineData("2026-12-30T14:00:00Z", 1, "2027-01-04")]
    // 24 май 2026 е неделя: понеделник 25 е преместен почивен ден.
    [InlineData("2026-05-22T07:00:00Z", 1, "2026-05-26")]
    // 6 септември 2026 е неделя: понеделник 7 е преместен почивен ден.
    [InlineData("2026-09-04T07:00:00Z", 1, "2026-09-08")]
    // 26 декември 2026 е събота: понеделник 28 е преместен почивен ден.
    [InlineData("2026-12-23T08:00:00Z", 1, "2026-12-29")]
    // 1 май 2027 е събота (и Велика събота): преместен е на вторник 4 май,
    // защото понеделник 3 е Великденски.
    [InlineData("2027-04-29T07:00:00Z", 1, "2027-05-05")]
    [InlineData("2027-04-29T07:00:00Z", 2, "2027-05-07")]
    // 25 и 26 декември 2027 са събота и неделя: 27 и 28 са преместени.
    [InlineData("2027-12-23T08:00:00Z", 1, "2027-12-29")]
    // 6 май 2024 съвпада с Великденския понеделник, не със събота или неделя:
    // нищо не се мести и 7 май е работен.
    [InlineData("2024-05-02T07:00:00Z", 1, "2024-05-07")]
    public void Kontrolnata_data_e_vyarna(string moment, int srok, string ochakvana)
    {
        var sega = DateTimeOffset.Parse(moment, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal);

        var prozorec = DeliveryDate.Prozorec(sega, srok, srok, ChasNaPriklyuchvane);

        Assert.Equal(DateOnly.ParseExact(ochakvana, "yyyy-MM-dd", CultureInfo.InvariantCulture), prozorec.Ot);
    }
}
