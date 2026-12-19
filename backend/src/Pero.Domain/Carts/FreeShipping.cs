namespace Pero.Domain.Carts;

/// <summary>
/// Състоянието на лентата „остават още X € до безплатна доставка“ (решение
/// Р101).
///
/// <paramref name="Prag"/> е нула, когато прагът е изключен — тогава лента
/// изобщо не се показва и <paramref name="Pokazva"/> е false. Иначе
/// <paramref name="Dostignat"/> казва коя от двете версии на лентата да се
/// нарисува, <paramref name="Ostatak"/> е сумата в текста, а
/// <paramref name="Dyal"/> — запълването, число от 0 до 1.
/// </summary>
public readonly record struct FreeShippingFacts(
    bool Pokazva,
    bool Dostignat,
    decimal Prag,
    decimal Ostatak,
    decimal Dyal);

/// <summary>
/// Прагът за безплатна доставка.
///
/// Правилото е чиста функция, защото лентата се рисува на ТРИ места: на
/// продуктовата страница (където сумата е количката плюс разглеждания
/// продукт), в количката и в мини количката. Прагът е изписан на три места на
/// ръка в макетите — точно затова тук е на едно.
///
/// Водещата причина за изоставяне на количка са разходите, които се появяват
/// късно (около 40% според Baymard). Лентата е обратното: тя казва цената на
/// доставката, преди човекът да е стигнал до плащането.
/// </summary>
public static class FreeShipping
{
    /// <summary>Прагът по подразбиране, както е в макетите: 50,00 €.</summary>
    public const decimal PragPoPodrazbirane = 50.00m;

    /// <summary>
    /// Състоянието на лентата при дадена сума и праг.
    ///
    /// Три ръба, всеки от които е бил дефект в някой магазин:
    /// прагът нула или по-малко значи „няма праг“, не „всичко е безплатно“;
    /// сума точно на прага Е достигнат праг (при <c>&gt;</c> вместо
    /// <c>&gt;=</c> поръчка за точно 50,00 € плаща доставка);
    /// остатъкът никога не е отрицателен, защото се изписва в текст.
    /// </summary>
    public static FreeShippingFacts Sastoyanie(decimal suma, decimal prag)
    {
        if (prag <= 0m)
        {
            return new FreeShippingFacts(
                Pokazva: false,
                Dostignat: false,
                Prag: 0m,
                Ostatak: 0m,
                Dyal: 0m);
        }

        if (suma >= prag)
        {
            return new FreeShippingFacts(
                Pokazva: true,
                Dostignat: true,
                Prag: prag,
                Ostatak: 0m,
                Dyal: 1m);
        }

        var ostatak = prag - suma;
        var dyal = suma <= 0m ? 0m : Math.Round(suma / prag, 4, MidpointRounding.AwayFromZero);

        return new FreeShippingFacts(
            Pokazva: true,
            Dostignat: false,
            Prag: prag,
            Ostatak: ostatak,
            Dyal: dyal);
    }

    /// <summary>
    /// Прагът от настройката. Липсваща или нечетима стойност връща прага по
    /// подразбиране, не нула: нулата значи „няма праг“ и би скрила лентата
    /// мълчаливо при първата печатна грешка в полето. Изрична нула обаче се
    /// уважава — това е начинът прагът да се изключи нарочно.
    /// </summary>
    public static decimal OtNastroyka(string? stoynost)
    {
        if (string.IsNullOrWhiteSpace(stoynost))
        {
            return PragPoPodrazbirane;
        }

        return decimal.TryParse(
            stoynost,
            System.Globalization.NumberStyles.Number,
            System.Globalization.CultureInfo.InvariantCulture,
            out var chislo) && chislo >= 0m
            ? chislo
            : PragPoPodrazbirane;
    }
}
