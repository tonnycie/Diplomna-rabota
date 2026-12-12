namespace Pero.Domain.Catalog;

/// <summary>
/// Фактите, от които се подрежда „Препоръчани“ (решение Р64). Нарочно са
/// само четири и нарочно идват отвън: правилото е чиста функция и се
/// проверява без база.
/// </summary>
public readonly record struct RecommendedFact(
    Guid Id,
    bool InStock,
    ProductKind Kind,
    DateTimeOffset? PublishedAt);

/// <summary>
/// Четирите подредби на каталога (решение Р65).
///
/// Класът НЕ се казва `SortOrder`, макар планът да го нарича така: `SortOrder`
/// е име на свойство в седем ентитета, а израз като `SortOrder.PriceAsc`
/// вътре в клас с такова свойство се разрешава към свойството и не компилира.
/// Същата причина, поради която атрибутът се казва `ProductAttribute`, а не
/// `Attribute`.
///
/// „Най-продавани“ и „По оценка“ ги НЯМА: първото иска поръчки (Етап 13),
/// второто — отзиви (Етап 16). О18 и О24 казват правилото ясно: не се
/// сортира по стойност, която картата не показва, а празна подредба в
/// падащото меню е обещание, което магазинът не може да изпълни.
/// </summary>
public static class CatalogSort
{
    /// <summary>Наличните първи, после разреждане по тип, после по-новите (Р64).</summary>
    public const string Recommended = "preporachani";

    public const string PriceAsc = "cena-nagore";

    public const string PriceDesc = "cena-nadolu";

    public const string Newest = "nay-novi";

    /// <summary>
    /// Редът е редът в падащото меню. Менюто показва текущата стойност и НЕ
    /// съдържа опция „Подреди по“: празен пръв ред е единственият, който
    /// посетителят не може да избере обратно.
    /// </summary>
    public static readonly string[] Vsichki = [Recommended, PriceAsc, PriceDesc, Newest];

    public const string ByPodrazbirane = Recommended;

    /// <summary>
    /// Познат ли е ключът. Празното е познато и значи подразбирането; всичко
    /// друго е 400 `catalog.unknown_sort`, не тиха подредба: адрес с
    /// `?sort=populyarnost` показва нещо, което посетителят не е поискал, и
    /// той няма как да разбере защо списъкът не е както очаква.
    /// </summary>
    public static bool Poznato(string? klyuch) =>
        string.IsNullOrWhiteSpace(klyuch)
        || Vsichki.Contains(klyuch.Trim().ToLowerInvariant(), StringComparer.Ordinal);

    public static string Normalizirai(string? klyuch) =>
        string.IsNullOrWhiteSpace(klyuch) ? ByPodrazbirane : klyuch.Trim().ToLowerInvariant();

    /// <summary>
    /// Подредбата „Препоръчани“: **наличните първи, после разреждане по тип,
    /// после по-новите** (Р64).
    ///
    /// Разреждането дава на всеки тип продукт място горе: ако писалките са
    /// двеста, а консумативите три, чистата подредба по дата би показала само
    /// писалки, а О24 иска всеки тип над 10% да се вижда в първите двайсет.
    /// Затова всеки продукт получава номер В РАМКИТЕ НА СВОЯ ТИП (най-новата
    /// писалка е №1, най-новото патронче също е №1) и подредбата тръгва по
    /// този номер — тоест първите позиции се редуват между типовете.
    ///
    /// Планът искаше `ROW_NUMBER() OVER (PARTITION BY Kind ...)` в SQL.
    /// Същото правило е ТУК, като чиста функция, и услугата я вика върху
    /// четирите тънки колони на съвпадналите продукти. Разликата е
    /// премерена: правило в SQL не се покрива с единичен тест, а точно това
    /// правило има нужда от тест, защото „разреждане“ е дума, която всеки
    /// разбира различно.
    /// </summary>
    public static IReadOnlyList<Guid> Preporachani(IEnumerable<RecommendedFact> fakti)
    {
        var spisak = fakti.ToList();

        var nomeraPoTip = spisak
            .GroupBy(fakt => fakt.Kind)
            .SelectMany(grupa => grupa
                .OrderByDescending(fakt => fakt.PublishedAt ?? DateTimeOffset.MinValue)
                .ThenBy(fakt => fakt.Id)
                .Select((fakt, nomer) => (fakt.Id, Nomer: nomer)))
            .ToDictionary(dvoyka => dvoyka.Id, dvoyka => dvoyka.Nomer);

        return spisak
            .OrderByDescending(fakt => fakt.InStock)
            .ThenBy(fakt => nomeraPoTip[fakt.Id])
            .ThenByDescending(fakt => fakt.PublishedAt ?? DateTimeOffset.MinValue)
            .ThenBy(fakt => fakt.Id)
            .Select(fakt => fakt.Id)
            .ToList();
    }
}
