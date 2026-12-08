namespace Pero.Domain.Catalog;

/// <summary>
/// Какво позволява видът на атрибута. Чисти функции, на едно място: същите
/// три правила се проверяват при създаване, при промяна и в панела, а
/// разминаване между трите места би дало форма, която приема нещо, което
/// услугата отказва.
/// </summary>
public static class AttributeRules
{
    /// <summary>
    /// Видовете, от които може да излезе ос на вариация. Ос значи бутон в
    /// селектора на продуктовата страница — тоест краен списък от стойности,
    /// които се виждат наведнъж. „Материал: месинг и лак“ е множество, не ос;
    /// теглото не е ос никога.
    /// </summary>
    public static readonly AttributeInputKind[] AxisKinds =
    [
        AttributeInputKind.Select,
        AttributeInputKind.Swatch,
    ];

    /// <summary>
    /// Видовете с речник от стойности. Шестте дебелини на перото са речник,
    /// който се подрежда и филтрира; теглото в грамове не е.
    /// </summary>
    public static readonly AttributeInputKind[] ValueKinds =
    [
        AttributeInputKind.Select,
        AttributeInputKind.MultiSelect,
        AttributeInputKind.Swatch,
    ];

    public static bool AllowsValues(AttributeInputKind kind) => ValueKinds.Contains(kind);

    public static bool CanBeVariantAxis(AttributeInputKind kind) => AxisKinds.Contains(kind);

    /// <summary>
    /// Единица има само числото. „139 мм“ като текст не се сортира и не
    /// позволява лента „от–до“ във филтрите.
    /// </summary>
    public static bool AllowsUnit(AttributeInputKind kind) => kind == AttributeInputKind.Number;

    /// <summary>
    /// Помощният текст е задължителен за ос и за филтър (решение Р31).
    /// Baymard мери, че 62–66% от сайтовете не обясняват филтрите си — а
    /// „стъб перо“ е дума, която купувачът на първа писалка не знае. Осите
    /// пък стоят в зоната на покупката, където непонятна дума спира избора.
    /// </summary>
    public static bool RequiresHelpText(bool isVariantAxis, bool isFilterable) =>
        isVariantAxis || isFilterable;
}
