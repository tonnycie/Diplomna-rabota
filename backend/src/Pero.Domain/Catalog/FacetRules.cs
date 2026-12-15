namespace Pero.Domain.Catalog;

/// <summary>
/// Правилата на филтрирането, като чисти функции. Трите неща, които
/// проучването мери като най-скъпи при конкурента, са точно тук:
///
/// 1. **Единичният избор убива филтрирането.** Baymard: сравняването на две
///    стойности през падащо меню с един избор отнема девет стъпки, а
///    участниците прилагат обичайно 5–6 филтъра. Затова И между типовете, ИЛИ
///    в рамките на тип — <see cref="Saotvetstva"/>.
/// 2. **Броят съвпадения не е украса.** Yee и колектив (CHI 2003): 82 празни
///    резултата без фасети срещу 26 с фасети. Опция с нула не се показва като
///    избираема — <see cref="Aktivna"/>.
/// 3. **Избор от един тип не бива да занулява своя тип.** Броенето за тип
///    прилага всички ДРУГИ филтри, но не и своя (О33) —
///    <see cref="DrugiKlyuchove"/>. Инак изборът на „черен“ скрива останалите
///    цветове и типът изчезва от панела, тоест вторият цвят става недостижим.
/// </summary>
public static class FacetRules
{
    /// <summary>
    /// Ключове в адреса, които НЕ са slug на атрибут. Проверява се, преди
    /// ключът да се търси в атрибутите: категория с атрибут „page“ би
    /// направила страницирането неразличимо от филтър.
    /// </summary>
    public static readonly string[] Rezervirani = ["page", "sort", "q", "cena"];

    /// <summary>
    /// Таван на стойностите в един ключ. Адрес с двеста стойности не е
    /// посетител, а заявка, която кара сървъра да строи `IN` списък от
    /// двеста елемента.
    /// </summary>
    public const int MaksimumStoynosti = 20;

    /// <summary>
    /// Може ли атрибутът да стане фасет. Иска три неща наведнъж: речник от
    /// стойности (значи slug-ове, а Р35 ги пази уникални в рамките на
    /// атрибута — тоест адресът е еднозначен), включен филтър (Р32) и активен
    /// атрибут.
    ///
    /// `Text`, `Number` и `Boolean` остават вън НАРОЧНО: стойността им живее
    /// при продукта като суров текст (Р29, Р43), значи няма какво да стане
    /// ключ в адреса. Числовият филтър иска лента „от–до“ със свои прагове на
    /// атрибут — това е различен вид контрола и влиза с III.А, не тук.
    /// Единственото изключение е цената, която не е атрибут и си има
    /// <see cref="PriceBuckets"/>.
    /// </summary>
    public static bool MozheDaBadeFasets(AttributeInputKind kind, bool isFilterable, bool isActive) =>
        isActive && isFilterable && AttributeRules.AllowsValues(kind);

    /// <summary>
    /// Избираема ли е опцията. Нула съвпадения значи неактивна, не скрита:
    /// Baymard иска посетителят да види, че опцията съществува, но е
    /// изчерпана от другите му избори — скритата опция изглежда като липсващ
    /// избор в магазина.
    /// </summary>
    public static bool Aktivna(int broySavpadeniya) => broySavpadeniya > 0;

    /// <summary>
    /// Другите ключове, с които се броят съвпаденията за даден тип. Цялото
    /// правило О33 е в един ред, защото е едно изречение: „всички без своя“.
    /// </summary>
    public static IReadOnlyList<string> DrugiKlyuchove(
        string klyuch,
        IEnumerable<string> vsichkiKlyuchove) =>
        vsichkiKlyuchove
            .Where(drug => !string.Equals(drug, klyuch, StringComparison.OrdinalIgnoreCase))
            .ToList();

    /// <summary>
    /// Стойностите на един ключ от адреса: разделени със запетая (Р63),
    /// изчистени, без повторения, с таван. Запетаята, а не повторен
    /// параметър — адресът е по-къс и четим, а slug-овете вече не съдържат
    /// запетая, защото минават през <c>Slug.Create</c>.
    /// </summary>
    public static IReadOnlyList<string> RazdeliStoynosti(string? stoynost)
    {
        if (string.IsNullOrWhiteSpace(stoynost))
        {
            return [];
        }

        return stoynost
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(edna => edna.ToLowerInvariant())
            .Distinct(StringComparer.Ordinal)
            .Take(MaksimumStoynosti)
            .ToList();
    }

    /// <summary>
    /// Съответства ли продуктът на избраните филтри: **И между типовете, ИЛИ
    /// в рамките на тип**. „Цвят: черен или син“ И „материал: месинг“.
    ///
    /// Услугата прави същото в SQL — две реализации на едно правило, точно
    /// онова, от което проектът вече е пострадал. Затова тази функция е
    /// ОРАКУЛ, а не втори път: интеграционният тест смята очаквания набор с
    /// нея и го сравнява с отговора на API-то. Разминат ли се, падат заедно.
    /// </summary>
    public static bool Saotvetstva(
        IReadOnlyDictionary<string, IReadOnlyList<string>> izbrani,
        IReadOnlyDictionary<string, IReadOnlyList<string>> naProdukta)
    {
        foreach (var (klyuch, stoynosti) in izbrani)
        {
            if (stoynosti.Count == 0)
            {
                continue;
            }

            if (!naProdukta.TryGetValue(klyuch, out var negovite))
            {
                return false;
            }

            if (!stoynosti.Any(edna => negovite.Contains(edna, StringComparer.Ordinal)))
            {
                return false;
            }
        }

        return true;
    }
}
