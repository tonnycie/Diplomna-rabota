namespace Pero.Domain.Shipping;

/// <summary>
/// Кой офис върви с кой метод на доставка (Р240).
///
/// Един източник за ДВЕ места: търсачката на витрината (какво се предлага) и
/// поръчката (какво се приема). Две копия на правилото се разминават, а
/// разминаването тук значи товарителница до автомат за метод „до гише“ или
/// офис на Спиди за метод на Еконт — пратка, която куриерът не приема.
/// </summary>
public static class OfficeRules
{
    /// <summary>
    /// Иска ли методът автомат: `locker` — да, `office` — не (само гишета),
    /// друг код — няма правило (и двете).
    /// </summary>
    public static bool? IskaAvtomat(string kod) => kod switch
    {
        ShippingCodes.DoAvtomat => true,
        ShippingCodes.DoOfis => false,
        _ => null,
    };

    /// <summary>
    /// Иска ли кодът избран офис по самата си природа (решение 3 от задачата):
    /// `office` и `locker` — винаги, `address` — никога, друг код — по избор
    /// на търговеца (null).
    /// </summary>
    public static bool? IskaOfis(string kod) => kod switch
    {
        ShippingCodes.DoOfis or ShippingCodes.DoAvtomat => true,
        ShippingCodes.DoAdres => false,
        _ => null,
    };

    /// <summary>
    /// Подхожда ли офисът на метода: видът (гише или автомат) по кода, а
    /// превозвачът — ако методът има такъв. Превозвачът се сравнява без
    /// разлика в регистъра и в интервалите в краищата: „еконт“ и „Еконт “ са
    /// един куриер, а не два.
    /// </summary>
    public static bool Podhozhda(
        string kod,
        string? prevozvachNaMetoda,
        string prevozvachNaOfisa,
        bool avtomat)
    {
        if (IskaAvtomat(kod) is { } iska && iska != avtomat)
        {
            return false;
        }

        return string.IsNullOrWhiteSpace(prevozvachNaMetoda)
            || string.Equals(
                prevozvachNaMetoda.Trim(),
                prevozvachNaOfisa.Trim(),
                StringComparison.OrdinalIgnoreCase);
    }
}
