namespace Pero.Domain.Reports;

/// <summary>
/// С какво се сравнява избраният период (задача „Анализи“, разширява Р162).
/// </summary>
public static class ReportComparison
{
    /// <summary>„Предходен период“: правилото зависи от готовия период, виж <see cref="ReportPreset"/>.</summary>
    public const string Period = "period";

    /// <summary>„Предходна година“: двата края с година назад.</summary>
    public const string Godina = "year";

    public const string PoPodrazbirane = Godina;

    public static readonly string[] Vsichki = [Period, Godina];

    public static bool Poznato(string? vid) =>
        vid is not null && Vsichki.Contains(vid, StringComparer.Ordinal);
}

/// <summary>
/// Готовите периоди на „Анализи“: „Днес“, „Този месец“, „Миналото тримесечие“…
///
/// Периодът се смята НА СЪРВЪРА, от българския „днес“ (`ShopTime`): браузърът
/// може да е в друга зона, а „Този месец“ на 1-во число в 00:30 трябва да е
/// новият месец и за човек с часовник в Лондон.
///
/// **Предходният период е календарен, не равен.** „Този месец“ на 15 декември
/// се сравнява с 1–15 ноември, не с 16–30 ноември: човекът пита „по-добре ли
/// съм от миналия месец по същото време“. Затова „до днес“ периодите местят и
/// двата края с месец (или тримесечие, година), а `AddMonths` сам свива
/// несъществуващия ден (31 → 30, 29.02 → 28.02). Завършените периоди
/// („Миналият месец“) се сравняват с ЦЕЛИЯ предходен. Само „Персонален“
/// остава на равния период от Р162.
/// </summary>
public static class ReportPreset
{
    public const string Dnes = "today";

    public const string Vchera = "yesterday";

    public const string Sedmica = "week";

    public const string MinalataSedmica = "last-week";

    public const string Mesec = "month";

    public const string MinaliyatMesec = "last-month";

    public const string Trimesechie = "quarter";

    public const string MinalotoTrimesechie = "last-quarter";

    public const string Godina = "year";

    public const string MinalataGodina = "last-year";

    /// <summary>
    /// „От началото“ (задача „Анализи → От началото“, решение 1): от деня на
    /// първата поръчка до днес. Готов период няма — началото е в базата, затова
    /// го дава <see cref="NachaloDoDnes"/>. Сравнение няма: преди първата поръчка
    /// няма нищо.
    /// </summary>
    public const string OtNachaloto = "all";

    /// <summary>Избраните дати. Единственият код, който иска „от“ и „до“.</summary>
    public const string Personalen = "custom";

    public const string PoPodrazbirane = Mesec;

    public static readonly string[] Vsichki =
    [
        Dnes,
        Vchera,
        Sedmica,
        MinalataSedmica,
        Mesec,
        MinaliyatMesec,
        Trimesechie,
        MinalotoTrimesechie,
        Godina,
        MinalataGodina,
        OtNachaloto,
        Personalen,
    ];

    public static bool Poznat(string? kod) =>
        kod is not null && Vsichki.Contains(kod, StringComparer.Ordinal);

    /// <summary>
    /// „От началото“: от деня на първата поръчка до днес. Без поръчки — само
    /// днешният ден, за да има страницата период с нули, а не грешка. Първа
    /// поръчка след днес (часовникът на сървъра е назад) също дава само днес:
    /// период, който завършва преди да е започнал, не съществува.
    /// </summary>
    /// <param name="parvaPorachka">Българският ден на първата поръчка, ако има такава.</param>
    public static Period NachaloDoDnes(DateOnly? parvaPorachka, DateOnly dnes) =>
        parvaPorachka is { } den && den <= dnes
            ? new Period(den, dnes)
            : new Period(dnes, dnes);

    /// <summary>
    /// Готовият период към днешния ден. За `custom`, `all` и за непознат код
    /// няма отговор: там датите идват от човека или от базата.
    /// </summary>
    public static Period? Obhvat(string kod, DateOnly dnes)
    {
        var ponedelnik = dnes.AddDays(-PonedelnikOtmestvane(dnes));
        var parviNaMeseca = new DateOnly(dnes.Year, dnes.Month, 1);
        var parviNaTrimesechieto = new DateOnly(dnes.Year, ((dnes.Month - 1) / 3 * 3) + 1, 1);
        var parviYanuari = new DateOnly(dnes.Year, 1, 1);

        return kod switch
        {
            Dnes => new Period(dnes, dnes),
            Vchera => new Period(dnes.AddDays(-1), dnes.AddDays(-1)),
            Sedmica => new Period(ponedelnik, dnes),
            MinalataSedmica => new Period(ponedelnik.AddDays(-7), ponedelnik.AddDays(-1)),
            Mesec => new Period(parviNaMeseca, dnes),
            MinaliyatMesec => new Period(parviNaMeseca.AddMonths(-1), parviNaMeseca.AddDays(-1)),
            Trimesechie => new Period(parviNaTrimesechieto, dnes),
            MinalotoTrimesechie => new Period(
                parviNaTrimesechieto.AddMonths(-3),
                parviNaTrimesechieto.AddDays(-1)),
            Godina => new Period(parviYanuari, dnes),
            MinalataGodina => new Period(parviYanuari.AddYears(-1), parviYanuari.AddDays(-1)),
            _ => null,
        };
    }

    /// <summary>
    /// Периодът, с който се сравнява. Непознатият вид сравнение се чете като
    /// „Предходна година“ — проверката за него е в услугата, тук е само сметката.
    /// </summary>
    public static Period Sravnenie(string kod, Period period, string vid)
    {
        if (vid != ReportComparison.Period)
        {
            return new Period(period.Ot.AddYears(-1), period.Do.AddYears(-1));
        }

        return kod switch
        {
            Dnes or Vchera => new Period(period.Ot.AddDays(-1), period.Do.AddDays(-1)),
            Sedmica or MinalataSedmica => new Period(period.Ot.AddDays(-7), period.Do.AddDays(-7)),
            Mesec => new Period(period.Ot.AddMonths(-1), period.Do.AddMonths(-1)),
            MinaliyatMesec => new Period(period.Ot.AddMonths(-1), period.Ot.AddDays(-1)),
            Trimesechie => new Period(period.Ot.AddMonths(-3), period.Do.AddMonths(-3)),
            MinalotoTrimesechie => new Period(period.Ot.AddMonths(-3), period.Ot.AddDays(-1)),
            Godina or MinalataGodina => new Period(period.Ot.AddYears(-1), period.Do.AddYears(-1)),
            _ => ReportPeriod.Predishniyat(period),
        };
    }

    private static int PonedelnikOtmestvane(DateOnly den) =>
        ((int)den.DayOfWeek + 6) % 7;
}
