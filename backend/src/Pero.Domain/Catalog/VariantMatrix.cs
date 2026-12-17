namespace Pero.Domain.Catalog;

/// <summary>Един вариант, сведен до това, което изборът на страницата иска.</summary>
/// <param name="VariantId">Ид на варианта.</param>
/// <param name="Axes">Съчетанието по оси: атрибут → стойност.</param>
/// <param name="IsActive">Изключеният вариант не участва в избора.</param>
/// <param name="InStock">Наличен ли е. Изчерпаният УЧАСТВА — той е видим.</param>
public readonly record struct VariantFact(
    Guid VariantId,
    IReadOnlyDictionary<Guid, Guid> Axes,
    bool IsActive,
    bool InStock);

/// <summary>
/// Състоянието на една стойност в селектора.
/// </summary>
public enum AxisValueState
{
    /// <summary>Избираема и налична.</summary>
    Available,

    /// <summary>Съществува, но е изчерпана. Видима и избираема (Р76).</summary>
    OutOfStock,

    /// <summary>Няма такъв вариант при текущия избор по другите оси.</summary>
    Impossible,
}

/// <summary>
/// Матрицата на вариантите, като чисти функции.
///
/// Проучването нарича единичния избор през падащо меню „критичната грешка“:
/// 28% от сайтовете още го ползват, а потребителите ПРОПУСКАТ селектора и
/// грешат след бутона. Затова всяка ос е редица от бутони (Р75), а всяка
/// стойност има състояние, не само етикет.
///
/// Трите състояния са различни неща и се рисуват различно:
///
/// - **Available** — има наличен вариант с тази стойност при текущия избор;
/// - **OutOfStock** — вариантът съществува, но е изчерпан. Остава ИЗБИРАЕМ:
///   посетителят трябва да може да го види и после да поиска известие;
/// - **Impossible** — такова съчетание няма. Бутонът остава ВИДИМ и неактивен
///   (Р76): скритият бутон кара посетителя да мисли, че цветът изобщо го няма
///   в магазина, а той просто не се прави с това перо.
///
/// Правилото за „възможно“ е същото като О33 при фасетите: своята ос НЕ
/// участва в условието. Инак изборът на цвят би направил всички останали
/// цветове невъзможни, защото нито един от тях не съвпада с избрания.
/// </summary>
public static class VariantMatrix
{
    /// <summary>
    /// Състоянието на една стойност по дадена ос, при текущия избор.
    /// </summary>
    public static AxisValueState Sastoyanie(
        IEnumerable<VariantFact> varianti,
        IReadOnlyDictionary<Guid, Guid> izbor,
        Guid os,
        Guid stoynost)
    {
        var vazmozhni = varianti
            .Where(variant => variant.IsActive)
            .Where(variant => Savpada(variant, izbor, bezOs: os))
            .Where(variant =>
                variant.Axes.TryGetValue(os, out var negova) && negova == stoynost)
            .ToList();

        if (vazmozhni.Count == 0)
        {
            return AxisValueState.Impossible;
        }

        return vazmozhni.Any(variant => variant.InStock)
            ? AxisValueState.Available
            : AxisValueState.OutOfStock;
    }

    /// <summary>
    /// Вариантът за пълен избор по всички оси, или `null`, когато изборът е
    /// непълен или съчетанието не съществува.
    /// </summary>
    public static VariantFact? Nameri(
        IEnumerable<VariantFact> varianti,
        IReadOnlyDictionary<Guid, Guid> izbor)
    {
        foreach (var variant in varianti)
        {
            if (!variant.IsActive)
            {
                continue;
            }

            if (variant.Axes.Count != izbor.Count)
            {
                continue;
            }

            if (Savpada(variant, izbor, bezOs: null))
            {
                return variant;
            }
        }

        return null;
    }

    /// <summary>
    /// Изборът по подразбиране, когато адресът не носи вариант: първият
    /// НАЛИЧЕН вариант, а ако всички са изчерпани — първият изобщо.
    ///
    /// Наличният е по подразбиране, защото страница, която се отваря на
    /// изчерпан вариант, изглежда като изчерпан продукт — а проучването брои
    /// точно това за „задънен край“.
    /// </summary>
    public static VariantFact? PoPodrazbirane(IEnumerable<VariantFact> varianti)
    {
        var aktivni = varianti.Where(variant => variant.IsActive).ToList();

        if (aktivni.Count == 0)
        {
            return null;
        }

        foreach (var variant in aktivni)
        {
            if (variant.InStock)
            {
                return variant;
            }
        }

        return aktivni[0];
    }

    /// <summary>
    /// Съвпада ли вариантът с избора. `bezOs` изважда една ос от условието —
    /// това е същото правило като <see cref="FacetRules.DrugiKlyuchove"/> и
    /// причината е същата: своята ос не бива да се брои срещу себе си.
    /// </summary>
    private static bool Savpada(
        VariantFact variant,
        IReadOnlyDictionary<Guid, Guid> izbor,
        Guid? bezOs)
    {
        foreach (var dvoyka in izbor)
        {
            if (bezOs is { } izvadena && dvoyka.Key == izvadena)
            {
                continue;
            }

            if (!variant.Axes.TryGetValue(dvoyka.Key, out var negova) || negova != dvoyka.Value)
            {
                return false;
            }
        }

        return true;
    }
}
