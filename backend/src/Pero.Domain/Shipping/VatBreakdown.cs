namespace Pero.Domain.Shipping;

/// <summary>
/// Данъчната разбивка на една сума с включен ДДС.
///
/// <paramref name="SBezDanak"/> е данъчната основа, <paramref name="Danak"/> —
/// данъкът, <paramref name="SDanak"/> — сумата, която клиентът плаща.
/// Трите са така, че основа + данък = сума ТОЧНО, без остатък от закръгляне.
/// </summary>
public readonly record struct VatFacts(decimal SBezDanak, decimal Danak, decimal SDanak, decimal Stavka);

/// <summary>
/// ДДС (решение Р110).
///
/// Цените се пазят С ВКЛЮЧЕН данък — както е било навсякъде досега — и
/// разбивката се смята обратно. Обратното (съхранение без данък) би значело,
/// че цената, която търговецът въвежда, не е цената, която клиентът вижда, а
/// всяко показване минава през умножение.
///
/// Данъкът се смята от ОБЩАТА сума, не ред по ред (Р112): сбор от закръглени
/// данъци по редове се разминава с данъка върху сбора, понякога с няколко
/// стотинки, а разминаването е видимо в документ, който е правен документ.
/// </summary>
public static class VatBreakdown
{
    /// <summary>Ставката по подразбиране за България.</summary>
    public const decimal StavkaPoPodrazbirane = 0.20m;

    /// <summary>
    /// Разбивката на сума с включен данък.
    ///
    /// Закръглява се ОСНОВАТА, а данъкът се получава като разлика. Обратното —
    /// да се закръгли данъкът и основата да е разлика — дава същия резултат в
    /// почти всички случаи и различен точно там, където половин стотинка пада
    /// между двете. Едно от двете трябва да е избрано изрично, и изборът е
    /// основата, защото тя е онова, което счетоводството сверява.
    /// </summary>
    public static VatFacts Ot(decimal sumaSDanak, decimal stavka)
    {
        if (stavka <= 0m)
        {
            return new VatFacts(sumaSDanak, 0m, sumaSDanak, 0m);
        }

        var osnova = Math.Round(sumaSDanak / (1m + stavka), 2, MidpointRounding.AwayFromZero);

        return new VatFacts(osnova, sumaSDanak - osnova, sumaSDanak, stavka);
    }

    /// <summary>
    /// Ставката от настройката. Записва се като десетична дроб („0.20“), не
    /// като проценти: „20“ и „0.20“ се разминават с двайсеткратно, а грешката
    /// се вижда чак във фактурата.
    ///
    /// Липсваща или нечетима стойност връща ставката по подразбиране, не нула:
    /// нулата значи „без ДДС“ и би направила всяка фактура невярна при първата
    /// печатна грешка в полето.
    /// </summary>
    public static decimal OtNastroyka(string? stoynost)
    {
        if (string.IsNullOrWhiteSpace(stoynost))
        {
            return StavkaPoPodrazbirane;
        }

        return decimal.TryParse(
            stoynost,
            System.Globalization.NumberStyles.Number,
            System.Globalization.CultureInfo.InvariantCulture,
            out var chislo) && Validna(chislo)
            ? chislo
            : StavkaPoPodrazbirane;
    }

    /// <summary>
    /// Ставка между нула и едно. Над единица е сигурна грешка — тя би значела
    /// данък над сто процента, тоест човек, въвел „20“ вместо „0.20“.
    /// </summary>
    public static bool Validna(decimal stavka) => stavka >= 0m && stavka < 1m;

    /// <summary>
    /// Регистрирана ли е фирмата по ДДС (`Shop.VatRegistered`, Р321).
    ///
    /// Липсваща или нечетима стойност значи „регистрирана“: така е работел
    /// магазинът досега, а настройка, изтрита по погрешка, не бива мълчаливо да
    /// махне данъка от фактурите. Отказът от регистрацията е изрично „false“.
    /// </summary>
    public static bool Registrirana(string? stoynost) =>
        !bool.TryParse(stoynost?.Trim(), out var registrirana) || registrirana;

    /// <summary>Стойността за настройката — с малки букви, както я чете <see cref="Registrirana"/>.</summary>
    public static string ZaNastroyka(bool registrirana) => registrirana ? "true" : "false";

    /// <summary>
    /// Ставката за НОВА поръчка (2.3). Без регистрация е нула, а цената не се
    /// сменя: цените са крайни (Р110), сменя се само данъкът в тях (Р321).
    /// Старите поръчки пазят своята (`Order.VatRate`) и не минават оттук.
    /// </summary>
    public static decimal Deystvashta(string? registrirana, string? stavka) =>
        Registrirana(registrirana) ? OtNastroyka(stavka) : 0m;
}
