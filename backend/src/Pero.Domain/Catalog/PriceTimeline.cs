namespace Pero.Domain.Catalog;

/// <summary>Един ред от историята на цените: какво е записано и кога (Р45, Р203).</summary>
public readonly record struct PriceRecord(
    DateTimeOffset ChangedAt,
    decimal Price,
    decimal? SalePrice,
    DateTimeOffset? SaleStartsAt,
    DateTimeOffset? SaleEndsAt);

/// <summary>
/// Историята помни кога цената е ЗАПИСАНА. Правилото за 30-те дни пита кога
/// е ВАЖАЛА (Р203). При насрочена промоция двете се разминават: записана на
/// 27 декември, тя тръгва на 10 януари и спира сама на 20-и, без нито един
/// нов ред.
/// </summary>
public static class PriceTimeline
{
    /// <summary>
    /// Цената, която посетителят е виждал, като поредица от смени до
    /// <paramref name="now"/>. Бъдещето не влиза, а две поредни точки
    /// никога не са с една и съща цена.
    /// </summary>
    public static IReadOnlyList<PricePoint> Build(
        IEnumerable<PriceRecord> records, DateTimeOffset now)
    {
        var redove = records.OrderBy(red => red.ChangedAt).ToList();
        var tochki = new List<PricePoint>();

        for (var nomer = 0; nomer < redove.Count; nomer++)
        {
            var red = redove[nomer];

            // Редът важи до следващия: записаното после отменя насроченото.
            DateTimeOffset? sledvasht = nomer + 1 < redove.Count
                ? redove[nomer + 1].ChangedAt
                : null;

            // Крайният момент още е промоция, затова редовната цена е от
            // следващия тик.
            DateTimeOffset?[] smeni =
                [red.ChangedAt, red.SaleStartsAt, red.SaleEndsAt?.AddTicks(1)];

            foreach (var moment in smeni.OfType<DateTimeOffset>().Order())
            {
                if (moment < red.ChangedAt || moment > now || moment >= sledvasht)
                {
                    continue;
                }

                var cena = VariantPrice.Tekushta(
                    red.Price, red.SalePrice, red.SaleStartsAt, red.SaleEndsAt, moment);

                if (tochki.Count == 0 || tochki[^1].Price != cena)
                {
                    tochki.Add(new PricePoint(moment, cena));
                }
            }
        }

        return tochki;
    }
}
