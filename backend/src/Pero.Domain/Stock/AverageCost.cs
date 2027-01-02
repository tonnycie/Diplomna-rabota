namespace Pero.Domain.Stock;

/// <summary>
/// Доставната цена на вариант — една, среднопретеглена (Р327).
///
/// Една цена на вариант, а не по партиди: магазинът не следи коя бройка от коя
/// доставка е излязла, а средната е онова, което счетоводството ползва, когато
/// не следи партиди. Цената се преписва в реда на поръчката в деня на продажбата,
/// затова по-късна доставка не сменя стара печалба.
/// </summary>
public static class AverageCost
{
    /// <summary>Четири знака: стотинката на бройка се губи при 10 000 бройки.</summary>
    public const int Znaci = 4;

    /// <summary>
    /// Новата средна след получена стока:
    /// `(налични × сегашна + получени × платена) / (налични + получени)`.
    ///
    /// „Налични“ е числото за продажба ПРЕДИ получаването. Без сегашна цена, или
    /// при нула и по-малко налични, новата е платената: нищо старо не тежи, а
    /// отрицателно число в средната би я изкривило.
    /// </summary>
    public static decimal Smetni(int nalichni, decimal? segashna, int polucheni, decimal platena)
    {
        if (segashna is not { } stara || nalichni <= 0 || polucheni <= 0)
        {
            return Math.Round(platena, Znaci, MidpointRounding.AwayFromZero);
        }

        var nova = ((nalichni * stara) + (polucheni * platena)) / (nalichni + polucheni);

        return Math.Round(nova, Znaci, MidpointRounding.AwayFromZero);
    }
}
