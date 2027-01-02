namespace Pero.Domain.Shipping;

/// <summary>Ред от количката, сведен до онова, което надбавката иска.</summary>
/// <param name="ClassName">Името на класа на варианта; `null` — без клас.</param>
/// <param name="Surcharge">Надбавката на класа в евро; `null` — без клас.</param>
/// <param name="InTotal">Влиза ли редът в сумата (Р104): недостъпният не оскъпява доставката.</param>
public readonly record struct SurchargeLine(string? ClassName, decimal? Surcharge, bool InTotal);

/// <summary>Избраната надбавка и името на класа ѝ — за реда „вкл. 1,50 € за „Чупливо““.</summary>
public readonly record struct SurchargeFacts(string Name, decimal Amount);

/// <summary>
/// Надбавката на класовете за доставка (Р318–Р320).
///
/// **Една за цялата поръчка: най-високата сред продуктите в нея.** Пратката е
/// една и куриерът я таксува веднъж; три чупливи чаши в една кутия не струват
/// три пъти повече за пренасяне. Сборът би наказал точно клиента, който купува
/// повече.
///
/// Чиста функция, защото се пита от три места — изгледа на количката,
/// поръчката и проверката на купон. Три преписа се разминават, а разминаване
/// тук значи `order.price_changed` на екрана, който току-що е показал цената.
/// </summary>
public static class ShippingSurcharge
{
    /// <summary>
    /// Най-високата надбавка сред редовете в сумата или `null`, когато няма.
    ///
    /// Клас с нула не дава нищо: иначе екранът би писал „вкл. 0,00 € за
    /// „Стандартно““. При равни надбавки печели по-ранното име (`Ordinal`), за
    /// да е името едно и също при всяко четене, независимо от реда в количката.
    /// </summary>
    public static SurchargeFacts? Izberi(IEnumerable<SurchargeLine> redove)
    {
        SurchargeFacts? nay = null;

        foreach (var red in redove)
        {
            if (!red.InTotal || red.Surcharge is not { } nadbavka || nadbavka <= 0m || red.ClassName is null)
            {
                continue;
            }

            if (nay is not { } dosega
                || nadbavka > dosega.Amount
                || (nadbavka == dosega.Amount && string.CompareOrdinal(red.ClassName, dosega.Name) < 0))
            {
                nay = new SurchargeFacts(red.ClassName, nadbavka);
            }
        }

        return nay;
    }
}
