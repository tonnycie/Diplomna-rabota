namespace Pero.Domain.Catalog;

/// <summary>
/// Правилата на групата вариации (Р222) — чисти функции, защото се питат и
/// от валидатора на входа, и от услугата при запис. Написани два пъти,
/// границите се разминават при първата поправка.
/// </summary>
public static class VariantGroupRules
{
    /// <summary>
    /// Списъкът от `PUT /variations` трябва да съдържа и САМИЯ продукт:
    /// семантиката е „групата на {id} вече се състои точно от тези
    /// продукти“, а група без собственика на страницата няма смисъл —
    /// напускане се казва със списък само от самия продукт.
    /// </summary>
    public static bool SadarzhaSamiyaProdukt(IReadOnlyCollection<Guid> memberIds, Guid productId) =>
        memberIds.Contains(productId);

    /// <summary>Един продукт се изброява веднъж: дубълът е грешка на входа.</summary>
    public static bool BezDubli(IReadOnlyCollection<Guid> memberIds) =>
        memberIds.Distinct().Count() == memberIds.Count;

    /// <summary>До <see cref="CatalogLimits.ProduktiVGrupaVariacii"/> продукта в група.</summary>
    public static bool VPredelaNaGrupata(int broyProdukti) =>
        broyProdukti <= CatalogLimits.ProduktiVGrupaVariacii;

    /// <summary>
    /// Група съществува само с два и повече члена. Група от един не казва
    /// нищо („този продукт е вариация на себе си“), затова услугата я
    /// разпуска в същата транзакция, в която членът е останал сам — и при
    /// напускане, и при „Махни“ на предпоследния, и при изтриване на продукт.
    /// </summary>
    public static bool ZhivaGrupa(int broyChlenove) => broyChlenove >= 2;
}
