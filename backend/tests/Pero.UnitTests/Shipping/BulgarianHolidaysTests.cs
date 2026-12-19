using Pero.Domain.Shipping;

namespace Pero.UnitTests.Shipping;

public class BulgarianHolidaysTests
{
    /// <summary>
    /// Трите години от критерий 5. Стойностите са проверени срещу календара,
    /// не срещу самия алгоритъм: тест, който повтаря формулата, не твърди
    /// нищо.
    /// </summary>
    [Theory]
    [InlineData(2025, 4, 20)]
    [InlineData(2026, 4, 12)]
    [InlineData(2027, 5, 2)]
    public void Pravoslavniyat_Velikden_se_smyata_varno(int godina, int mesec, int den)
    {
        Assert.Equal(new DateOnly(godina, mesec, den), BulgarianHolidays.PravoslavenVelikden(godina));
    }

    [Fact]
    public void Chetirite_dni_okolo_Velikden_ne_sa_rabotni()
    {
        var praznici = BulgarianHolidays.Za(2026);
        var velikden = new DateOnly(2026, 4, 12);

        Assert.Contains(velikden.AddDays(-2), praznici); // Разпети петък
        Assert.Contains(velikden.AddDays(-1), praznici); // Велика събота
        Assert.Contains(velikden, praznici);
        Assert.Contains(velikden.AddDays(1), praznici);  // Втори ден
    }

    [Fact]
    public void Nepodvizhnite_praznici_sa_v_nabora()
    {
        var praznici = BulgarianHolidays.Za(2026);

        Assert.Contains(new DateOnly(2026, 1, 1), praznici);
        Assert.Contains(new DateOnly(2026, 3, 3), praznici);
        Assert.Contains(new DateOnly(2026, 5, 1), praznici);
        Assert.Contains(new DateOnly(2026, 5, 6), praznici);
        Assert.Contains(new DateOnly(2026, 5, 24), praznici);
        Assert.Contains(new DateOnly(2026, 9, 6), praznici);
        Assert.Contains(new DateOnly(2026, 9, 22), praznici);
        Assert.Contains(new DateOnly(2026, 12, 24), praznici);
        Assert.Contains(new DateOnly(2026, 12, 25), praznici);
        Assert.Contains(new DateOnly(2026, 12, 26), praznici);
    }

    [Fact]
    public void Obiknoven_vtornik_ne_e_praznik()
    {
        var praznici = BulgarianHolidays.Za(2026);

        Assert.True(BulgarianHolidays.ERabotenDen(new DateOnly(2026, 2, 10), praznici));
    }

    [Fact]
    public void Sabota_i_nedelya_ne_sa_rabotni()
    {
        var praznici = BulgarianHolidays.Za(2026);

        Assert.False(BulgarianHolidays.ERabotenDen(new DateOnly(2026, 2, 7), praznici));
        Assert.False(BulgarianHolidays.ERabotenDen(new DateOnly(2026, 2, 8), praznici));
    }

    [Fact]
    public void Praznik_v_raboten_den_ne_e_raboten()
    {
        var praznici = BulgarianHolidays.Za(2026);

        // 3 март 2026 е вторник.
        Assert.Equal(DayOfWeek.Tuesday, new DateOnly(2026, 3, 3).DayOfWeek);
        Assert.False(BulgarianHolidays.ERabotenDen(new DateOnly(2026, 3, 3), praznici));
    }
}
