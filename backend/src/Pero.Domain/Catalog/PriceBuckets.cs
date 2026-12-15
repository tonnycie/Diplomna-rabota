using System.Globalization;

namespace Pero.Domain.Catalog;

/// <summary>
/// Един праг на ценовия филтър: „от 50 до 100 €“. <see cref="To"/> празно
/// значи „и нагоре“ — последният праг е отворен нарочно, за да не изчезне
/// най-скъпата писалка от филтъра в деня, в който влезе по-скъпа.
///
/// Долната граница ВКЛЮЧВА, горната НЕ: продукт за точно 100 € е в
/// „100–200“, не и в „50–100“. Инак сборът на броячите е по-голям от общия
/// брой и панелът изглежда счупен, без да е.
/// </summary>
public readonly record struct PriceBucket(decimal From, decimal? To)
{
    /// <summary>Стойността в адреса: `cena=50-100` или `cena=1000-` (Р63).</summary>
    public string Key => To is null
        ? $"{From:0}-"
        : $"{From:0}-{To:0}";

    public bool Contains(decimal cena) => cena >= From && (To is null || cena < To);
}

/// <summary>
/// Праговете на ценовия филтър (чиста функция, част от решение Р63).
///
/// Прагове по стълба от кръгли числа, отрязана по истинския диапазон на
/// резултата — не фиксирани за целия магазин и не изчислени като квантили.
/// Причините са две: Baymard иска кръгли, предвидими интервали, а квантилите
/// дават „от 137 до 282 €“, което посетителят не разпознава като избор; от
/// друга страна фиксирана стълба за целия магазин би показала „над 1000 €“ в
/// категория, където всичко е под 30 € — тоест опция с нула, която О33
/// забранява.
/// </summary>
public static class PriceBuckets
{
    /// <summary>
    /// Стълбата в евро. Кръгли числа, сгъстени в долния край, защото там са
    /// повечето продукти: консумативите са между 3 и 25 €, а писалките се
    /// разреждат нагоре.
    /// </summary>
    public static readonly decimal[] Pragove =
        [10m, 25m, 50m, 100m, 200m, 300m, 500m, 750m, 1000m, 1500m, 2000m];

    /// <summary>
    /// Най-много интервала в един филтър. Шест е таванът, при който списъкът
    /// още се чете наведнъж; повече интервали е същият проблем като никакви —
    /// посетителят не ги сравнява, а ги прескача.
    /// </summary>
    public const int MaksimumIntervali = 6;

    /// <summary>
    /// Интервалите за резултат с цени между <paramref name="naiMalka"/> и
    /// <paramref name="naiGolyama"/>.
    ///
    /// Празен списък значи „не рисувай ценовия филтър“ — когато между двете
    /// цени няма праг от стълбата, целият резултат влиза в един интервал, а
    /// филтър с една опция не филтрира нищо. По-добре мястото да остане на
    /// филтър, който върши работа.
    /// </summary>
    public static IReadOnlyList<PriceBucket> Buckets(decimal naiMalka, decimal naiGolyama)
    {
        if (naiGolyama <= naiMalka)
        {
            return [];
        }

        var rezove = Pragove
            .Where(prag => prag > naiMalka && prag < naiGolyama)
            .ToList();

        if (rezove.Count == 0)
        {
            return [];
        }

        rezove = Razredi(rezove, MaksimumIntervali - 1);

        var intervali = new List<PriceBucket>(rezove.Count + 1);
        var dolna = 0m;

        foreach (var rez in rezove)
        {
            intervali.Add(new PriceBucket(dolna, rez));
            dolna = rez;
        }

        intervali.Add(new PriceBucket(dolna, null));

        return intervali;
    }

    /// <summary>
    /// Стойността от адреса: `50-100`, `1000-`, `-50`. Празно в единия край е
    /// законно; неразбираемо число НЕ е. `50-abc` дава нищо, а услугата
    /// отказва с `catalog.unknown_filter`: адрес, който показва нефилтриран
    /// резултат, докато посетителят вижда филтър в лентата си, лъже.
    /// </summary>
    public static PriceBucket? Parse(string? stoynost)
    {
        if (string.IsNullOrWhiteSpace(stoynost))
        {
            return null;
        }

        var chasti = stoynost.Split('-');

        if (chasti.Length != 2)
        {
            return null;
        }

        if (!ProbvaiChislo(chasti[0], out var dolna) || !ProbvaiChislo(chasti[1], out var gorna))
        {
            return null;
        }

        var ot = dolna ?? 0m;

        if (ot < 0m || gorna < 0m || (gorna is not null && gorna <= ot))
        {
            return null;
        }

        return new PriceBucket(ot, gorna);
    }

    /// <summary>
    /// Разрежда прагове над тавана, вместо да отреже последните: отрязването
    /// би махнало скъпия край и филтърът не би стигал до най-скъпия продукт.
    /// Избира се равномерно по позиция, с което първият и последният винаги
    /// остават.
    /// </summary>
    private static List<decimal> Razredi(List<decimal> rezove, int gorenPredel)
    {
        if (rezove.Count <= gorenPredel)
        {
            return rezove;
        }

        if (gorenPredel <= 1)
        {
            return [rezove[0]];
        }

        var izbrani = new List<decimal>(gorenPredel);

        for (var i = 0; i < gorenPredel; i++)
        {
            var poziciya = (int)Math.Round((double)i * (rezove.Count - 1) / (gorenPredel - 1));
            var stoynost = rezove[poziciya];

            if (!izbrani.Contains(stoynost))
            {
                izbrani.Add(stoynost);
            }
        }

        return izbrani;
    }

    /// <summary>
    /// Числото или нищо, с разлика между „празно“ и „сгрешено“. Празното е
    /// законно („и нагоре“), сгрешеното дава `false` и целият филтър се
    /// отказва.
    /// </summary>
    private static bool ProbvaiChislo(string chast, out decimal? stoynost)
    {
        stoynost = null;

        if (string.IsNullOrWhiteSpace(chast))
        {
            return true;
        }

        if (!decimal.TryParse(
                chast.Trim(),
                NumberStyles.Number,
                CultureInfo.InvariantCulture,
                out var chislo))
        {
            return false;
        }

        stoynost = chislo;

        return true;
    }
}
