namespace Pero.Domain.Seo;

/// <summary>
/// Каноничният адрес (решение Р54). Изчислява се от маршрута, не се пази в
/// базата: поле би позволило канонически адрес, който сочи към страница,
/// която вече не съществува, и никой не би забелязал.
///
/// Google, за странирането: „Не насочвай каноническия адрес на всяка страница
/// към първата.“ Това е най-често допусканата грешка — затова `page` остава
/// в адреса, а всичко останало пада.
/// </summary>
public static class CanonicalUrl
{
    /// <summary>
    /// Параметрите, които са част от каноничния адрес. Само страницата:
    /// филтрите и подредбата правят вариант на един и същи списък, а те не
    /// се индексират.
    /// </summary>
    public static readonly string[] KanonichniParametri = ["page"];

    /// <summary>
    /// Адресът без домейн, с `?page=n` само когато страницата не е първата.
    /// `page=1` пада нарочно: два адреса за една и съща страница са точно
    /// онова, което каноничният адрес съществува да предотврати.
    /// </summary>
    public static string Pat(string path, IEnumerable<KeyValuePair<string, string?>> query)
    {
        var izchisten = Normalizirai(path);
        var stranica = Stranica(query);

        return stranica > 1 ? izchisten + "?page=" + stranica : izchisten;
    }

    /// <summary>Пълният адрес. `origin` е схема и хост, без наклонена черта в края.</summary>
    public static string Palen(
        string origin,
        string path,
        IEnumerable<KeyValuePair<string, string?>> query) =>
        origin.TrimEnd('/') + Pat(path, query);

    /// <summary>
    /// Филтриран ли е адресът: има ли параметър извън каноничните. Сортиране
    /// и филтър са едно и също за търсачката — вариант на същия списък.
    /// </summary>
    public static bool Filtriran(IEnumerable<KeyValuePair<string, string?>> query) =>
        query.Any(dvoyka =>
            !KanonichniParametri.Contains(dvoyka.Key, StringComparer.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(dvoyka.Value));

    /// <summary>
    /// Номерът на страницата, или 1. Неразбираема стойност се чете като
    /// първа страница: `?page=abc` не бива да дава канонически адрес с „abc“
    /// в него.
    /// </summary>
    public static int Stranica(IEnumerable<KeyValuePair<string, string?>> query)
    {
        var stoynost = query
            .FirstOrDefault(dvoyka =>
                string.Equals(dvoyka.Key, "page", StringComparison.OrdinalIgnoreCase))
            .Value;

        return int.TryParse(stoynost, out var nomer) && nomer > 1 ? nomer : 1;
    }

    /// <summary>
    /// Един и същи адрес не бива да има две изписвания. Малки букви, без
    /// повтаряща се наклонена черта, без черта в края (освен за корена).
    /// </summary>
    private static string Normalizirai(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return "/";
        }

        var chasti = path.Split('/', StringSplitOptions.RemoveEmptyEntries);

        return chasti.Length == 0 ? "/" : "/" + string.Join('/', chasti);
    }
}
