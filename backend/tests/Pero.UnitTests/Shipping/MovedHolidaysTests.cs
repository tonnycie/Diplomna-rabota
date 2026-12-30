using Pero.Domain.Shipping;

namespace Pero.UnitTests.Shipping;

/// <summary>
/// Преместените почивни дни (чл. 154, ал. 2 от КТ, решение 7): официален
/// празник в събота или неделя, без Великденските, прави неработен първия
/// работен ден след себе си. Стойностите са от календара, не от алгоритъма.
/// </summary>
public class MovedHolidaysTests
{
    [Theory]
    [InlineData(2026, 5, 25)]   // 24 май, неделя
    [InlineData(2026, 9, 7)]    // 6 септември, неделя
    [InlineData(2026, 12, 28)]  // 26 декември, събота
    [InlineData(2027, 5, 4)]    // 1 май, събота; 3 май е Великденски
    [InlineData(2027, 12, 27)]  // 25 декември, събота
    [InlineData(2027, 12, 28)]  // 26 декември, неделя
    [InlineData(2022, 12, 27)]  // 24 декември, събота; 26-и е празник
    [InlineData(2022, 12, 28)]  // 25 декември, неделя
    public void Premesteniyat_den_ne_e_raboten(int godina, int mesec, int den)
    {
        Assert.False(BulgarianHolidays.ERabotenDen(new DateOnly(godina, mesec, den), BulgarianHolidays.Za(godina)));
    }

    /// <summary>
    /// Великденските дни не се местят: Велика събота и Великден са винаги в
    /// събота и неделя, а местенето им би направило вторника неработен.
    /// </summary>
    [Fact]
    public void Velikdenskite_dni_ne_se_mestyat()
    {
        // Великден 2026 е 12 април; понеделник 13 е празник, вторник 14 — работен.
        Assert.True(BulgarianHolidays.ERabotenDen(new DateOnly(2026, 4, 14), BulgarianHolidays.Za(2026)));
    }

    /// <summary>Празник в работен ден не мести нищо: денят след него е работен.</summary>
    [Theory]
    [InlineData(2024, 5, 7)]  // 6 май 2024 е Великденски понеделник
    [InlineData(2027, 1, 4)]  // 1 януари 2027 е петък
    [InlineData(2026, 3, 4)]  // 3 март 2026 е вторник
    public void Praznik_v_raboten_den_ne_mesti_nishto(int godina, int mesec, int den)
    {
        Assert.True(BulgarianHolidays.ERabotenDen(new DateOnly(godina, mesec, den), BulgarianHolidays.Za(godina)));
    }
}
