namespace Pero.Domain.Reports;

/// <summary>
/// Какво показва стрелката до числото.
///
/// Три състояния, не две: „няма с какво да се сравни“ е различно от „не се е
/// променило“. Екран, който рисува нула процента за първата седмица на
/// магазина, казва неистина.
/// </summary>
public static class TrendKind
{
    /// <summary>И двата периода са нула — няма движение и няма процент.</summary>
    public const string Nikakvo = "none";

    public const string Nagore = "up";

    public const string Nadolu = "down";

    /// <summary>Еднакви числа.</summary>
    public const string Ravno = "flat";

    /// <summary>От нула нагоре: процент няма, думата е „ново“.</summary>
    public const string Novo = "new";
}

/// <param name="Vid">Едно от `TrendKind`.</param>
/// <param name="Procent">
/// Промяната в проценти, закръглена до цяло. `null`, когато процент не може да
/// се смята: при `Nikakvo` и при `Novo`.
/// </param>
/// <param name="Predi">Числото на предходния период — показва се до стрелката.</param>
public readonly record struct TrendIzhod(string Vid, int? Procent, decimal Predi);

/// <summary>
/// Промяната между два равни периода (Етап 14, Р162).
///
/// Числото без сравнение не казва нищо: „1 840 € за седмицата“ е факт, а
/// „1 840 €, с 12% повече от предишната седмица“ е новина.
///
/// Трите особени случая, заради които това е чиста функция с тестове, а не
/// едно деление на мястото си:
///
/// - **от нула нагоре** — процент не съществува (деление на нула), затова
///   отговорът е дума: „ново“;
/// - **към нула** — винаги −100%, и това е вярно;
/// - **нула към нула** — не е „равно“, а „няма движение“: магазин без
///   поръчки в двата периода не бива да получи зелена стрелка.
/// </summary>
public static class Trend
{
    public static TrendIzhod Smetni(decimal sega, decimal predi)
    {
        if (predi == 0m && sega == 0m)
        {
            return new TrendIzhod(TrendKind.Nikakvo, null, predi);
        }

        if (predi == 0m)
        {
            return new TrendIzhod(TrendKind.Novo, null, predi);
        }

        if (sega == predi)
        {
            return new TrendIzhod(TrendKind.Ravno, 0, predi);
        }

        // Закръгляване НАВЪН от нулата: 0,5% нагоре става 1%, не 0%. Стрелка
        // нагоре до „0%“ е противоречие на един ред.
        var promyana = (sega - predi) / Math.Abs(predi) * 100m;
        var procent = (int)Math.Round(promyana, MidpointRounding.AwayFromZero);

        // Много малка промяна дава 0 след закръглянето, но посоката я има.
        // Показва се като 1%, за да не спори стрелката с числото до себе си.
        if (procent == 0)
        {
            procent = promyana > 0 ? 1 : -1;
        }

        return new TrendIzhod(
            procent > 0 ? TrendKind.Nagore : TrendKind.Nadolu,
            procent,
            predi);
    }
}
