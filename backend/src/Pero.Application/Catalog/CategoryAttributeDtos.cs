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
    bool IsActive);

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

/// <summary>Един ред от заявката: кой атрибут и свит ли е при отваряне.</summary>
public record CategoryAttributeBinding(Guid AttributeId, bool IsCollapsed);

/// <summary>
/// Цялата връзка наведнъж: редът в списъка е редът на филтрите. Същото
/// съображение като при `reorder` на категориите — добавяне по един оставя
/// подредба, която зависи от това коя заявка е стигнала първа. Празен списък
/// значи „без свои филтри“, при което категорията пак може да наследи.
/// </summary>
public record CategoryAttributesRequest(IReadOnlyList<CategoryAttributeBinding> Attributes);
