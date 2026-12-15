namespace Pero.Application.Catalog;

/// <summary>
/// Един филтър в категорията. Връзката носи само реда и свитостта — името,
/// видът и бройката стойности идват от атрибута и се връщат тук, за да не
/// дърпа панелът всеки атрибут поотделно, за да нарисува лентата отстрани.
/// </summary>
public record CategoryAttributeItem(
    Guid AttributeId,
    string Name,
    string Slug,
    string InputKind,
    string? HelpText,
    string? Unit,
    bool IsVariantAxis,
    int ValueCount,
    int SortOrder,
    bool IsCollapsed,
    bool IsActive,

    // Филтрира ли се въобще този атрибут. Витрината в Етап 7 иска и него:
    // атрибут, изключен като филтър, след като вече е закачен за категория,
    // не бива да се рисува като фасет. Отказът при запис (Етап 4) пази
    // новите връзки, но не и старите.
    bool IsFilterable,

    // Промотиран ли е филтърът — над решетката, преди страничната лента
    // (решение Р66).
    bool IsPromoted);

/// <summary>
/// Филтрите на категорията (решение Р37).
///
/// Когато категорията няма своя връзка, се връщат филтрите на най-близкия
/// предшественик, който има. Причината е в дървото: шест нива по пет филтъра
/// значат една и съща работа, повторена на всеки възел, а „Писалки с перо“ и
/// „Писалки с перо / Lamy“ почти винаги се филтрират еднакво.
///
/// Наследяването е правило при четене, не записан ред — затова
/// <c>InheritedFromCategoryId</c> казва чии са филтрите. Панелът показва
/// „наследени от „X“ “ и бутон „Направи свои“, вместо да остави редактора да
/// мисли, че са негови и да ги пренарежда на чуждо място. Записът винаги е
/// върху самата категория.
/// </summary>
public record CategoryAttributesResult(
    Guid CategoryId,
    Guid? InheritedFromCategoryId,
    string? InheritedFromName,
    IReadOnlyList<CategoryAttributeItem> Attributes);

/// <summary>
/// Един ред от заявката: кой атрибут, свит ли е при отваряне и промотиран ли
/// е. Двете отметки са РАЗЛИЧНИ неща: свитият стои в лентата, но затворен;
/// промотираният стои над решетката (Р66).
/// </summary>
public record CategoryAttributeBinding(Guid AttributeId, bool IsCollapsed, bool IsPromoted);

/// <summary>
/// Цялата връзка наведнъж: редът в списъка е редът на филтрите. Същото
/// съображение като при `reorder` на категориите — добавяне по един оставя
/// подредба, която зависи от това коя заявка е стигнала първа. Празен списък
/// значи „без свои филтри“, при което категорията пак може да наследи.
/// </summary>
public record CategoryAttributesRequest(IReadOnlyList<CategoryAttributeBinding> Attributes);
