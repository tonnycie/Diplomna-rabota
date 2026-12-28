namespace Pero.Domain.Catalog;

/// <summary>
/// Секциите на продуктовата страница, които МОГАТ да отпаднат. Секциите, които
/// винаги са налице (галерия, заглавен блок, цена, производител), не са тук —
/// изброяване на нещо, което няма правило, е само втори списък за поддържане.
/// </summary>
public enum ProductSection
{
    /// <summary>4. Вариации. Отпада при продукт с един вариант.</summary>
    Variants,

    /// <summary>5. Гравиране и персонализация.</summary>
    Engraving,

    /// <summary>9. Акценти.</summary>
    Highlights,

    /// <summary>11. Помощ при избора (помощният текст на оста).</summary>
    ChoiceHelp,

    /// <summary>18. Съвместими консумативи — „работи с“.</summary>
    Compatible,

    /// <summary>18 обърнато. „Подходящо за“ — за самия консуматив.</summary>
    FitsWith,

    /// <summary>„От по-висок клас“: избраното на ръка предложение (Р212).</summary>
    Upsells,

    /// <summary>19. Алтернативи.</summary>
    Alternatives,

    /// <summary>
    /// Редицата връзки към членовете на групата вариации (Р221): всяка
    /// разцветка е отделен продукт, кръгчето води към неговата страница.
    /// Отделна от <see cref="Variants"/> — вътрешния избор на вариант, който
    /// остава изключен по Р211.
    /// </summary>
    VariantLinks,
}

/// <summary>Фактите за един продукт, от които зависи кои секции се показват.</summary>
/// <param name="Kind">Типът (11.2).</param>
/// <param name="HasVariantAxes">Има ли поне една ос с повече от една стойност.</param>
/// <param name="EngravingAllowed">Отметката от Етап 5.</param>
/// <param name="HighlightCount">Колко спецификации са отметнати като акцент.</param>
/// <param name="HasAxisHelp">Има ли помощен текст по някоя ос (Р31).</param>
/// <param name="CompatibleCount">Колко консуматива са закачени за продукта.</param>
/// <param name="FitsWithCount">За колко продукта е подходящ той самият.</param>
/// <param name="AlternativeCount">Колко алтернативи е намерила заявката.</param>
/// <param name="UpsellCount">Колко карти има „От по-висок клас“ (Р212).</param>
/// <param name="VariationCount">
/// Колко ПУБЛИКУВАНИ члена има групата вариации, включително самия продукт
/// (Р221). Най-отзад и със стойност по подразбиране: фактите се подават по
/// позиция и нов факт по средата би разместил старите тихо.
/// </param>
public readonly record struct ProductFacts(
    ProductKind Kind,
    bool HasVariantAxes,
    bool EngravingAllowed,
    int HighlightCount,
    bool HasAxisHelp,
    int CompatibleCount,
    int FitsWithCount,
    int AlternativeCount,
    int UpsellCount,
    int VariationCount = 0);

/// <summary>
/// Матрицата „секция × тип продукт“ (глава 11.3 от проучването), като чиста
/// функция.
///
/// Причината тя изобщо да съществува е едно изречение от проучването:
/// каталогът върви от пълнител за 11 лв. до писалка за 950 лв., почти
/// деветдесеткратна разлика, и „шаблон, който показва едни и същи 22 секции и
/// за двата, произвежда празни блокове със заглавия“. Празният таб
/// „РЕВЮТА (0)“ у конкурента е точно този дефект.
///
/// Затова всяка секция има ПРАВИЛО, а не просто място, и отпадането е ПЪЛНО:
/// заглавието изчезва заедно със съдържанието.
///
/// Правилото е на две нива и двете трябва да са изпълнени:
///
/// 1. **Типът допуска ли секцията изобщо** — матрицата 11.3. Консуматив не се
///    гравира, каквото и да е отметнато в панела.
/// 2. **Има ли съдържание** — броят. Секция „акценти“ без нито един акцент е
///    празен блок със заглавие, пък бил той и позволен за типа.
///
/// Нивата са две, защото смесени в едно дават тих бъг: редактор, отметнал
/// „гравиране“ на патронче, би видял секцията и би решил, че е така по замисъл.
/// </summary>
public static class ProductSections
{
    /// <summary>Колко акцента иска проучването, по тип (9 в матрицата).</summary>
    public static int PreporachaniAkcenti(ProductKind kind) => kind switch
    {
        ProductKind.Instrument => 6,
        ProductKind.GiftSet => 4,
        ProductKind.Consumable => 2,
        _ => 3,
    };

    /// <summary>Таван на акцентите. Над него списъкът спира да се сканира.</summary>
    public const int MaksimumAkcenti = 6;

    /// <summary>
    /// Показва ли се секцията. Двете нива — типът и съдържанието — се питат
    /// отделно и в този ред.
    /// </summary>
    public static bool Pokazva(ProductSection sekciya, ProductFacts fakti) =>
        TipatDopuska(sekciya, fakti.Kind) && ImaSadarzhanie(sekciya, fakti);

    /// <summary>
    /// Първото ниво: матрицата 11.3. Тук няма числа — само „този тип продукт
    /// има ли изобщо такава секция“.
    /// </summary>
    public static bool TipatDopuska(ProductSection sekciya, ProductKind kind) => sekciya switch
    {
        // Вариации: при аксесоар само по цвят, при консуматив само по цвят или
        // дебелина — но и двете са „има ли оси“, тоест второто ниво ги отсява.
        // Комплектът и достъпният инструмент нямат вариации по замисъл.
        ProductSection.Variants =>
            kind is ProductKind.Instrument or ProductKind.Consumable or ProductKind.Accessory,

        // Гравиране: задължително при луксозния инструмент и при комплекта,
        // „при възможност“ при достъпния и при аксесоара, НИКОГА при
        // консуматива — патронче не се гравира.
        ProductSection.Engraving => kind is not ProductKind.Consumable,

        // Акценти, по-висок клас, алтернативи: всички типове.
        ProductSection.Highlights or ProductSection.Upsells or ProductSection.Alternatives => true,

        // Помощ при избора: при луксозния инструмент (перото) и при
        // консуматива (съвместимостта). При останалите няма какво да се
        // обяснява — изборът е един.
        ProductSection.ChoiceHelp =>
            kind is ProductKind.Instrument or ProductKind.Consumable,

        // „Работи с“ — за инструментите, комплекта и аксесоара.
        // За консуматива връзката се чете обърнато.
        ProductSection.Compatible => kind is not ProductKind.Consumable,

        // „Подходящо за“ — само за консуматива. Това е цялата причина Р44 да
        // пази една таблица с две четения.
        ProductSection.FitsWith => kind is ProductKind.Consumable,

        // Връзки към членовете на групата вариации: за ВСИЧКИ типове (Р221).
        // Матрицата 11.3 ограничаваше вътрешния избор на вариант, не връзките
        // между самостоятелни продукти — мастило в друг цвят е отделен
        // продукт и редицата му е на място и при консуматив.
        ProductSection.VariantLinks => true,

        _ => false,
    };

    /// <summary>
    /// Второто ниво: има ли какво да се покаже. Празна секция със заглавие е
    /// дефектът, заради който матрицата изобщо съществува.
    /// </summary>
    private static bool ImaSadarzhanie(ProductSection sekciya, ProductFacts fakti) => sekciya switch
    {
        ProductSection.Variants => fakti.HasVariantAxes,
        ProductSection.Engraving => fakti.EngravingAllowed,
        ProductSection.Highlights => fakti.HighlightCount > 0,
        ProductSection.ChoiceHelp => fakti.HasAxisHelp,
        ProductSection.Compatible => fakti.CompatibleCount > 0,
        ProductSection.FitsWith => fakti.FitsWithCount > 0,
        ProductSection.Upsells => fakti.UpsellCount > 0,
        ProductSection.Alternatives => fakti.AlternativeCount > 0,

        // Броят включва и самия продукт, затова секцията иска поне ДВА:
        // редица от едно кръгче е самият продукт и не предлага нищо.
        ProductSection.VariantLinks => fakti.VariationCount > 1,
        _ => false,
    };
}
