namespace Pero.Domain.Catalog;

/// <summary>
/// Правилата на бъндъла (Р218, Р219) — чисти функции, защото се питат на
/// три места: формата преди заявка, валидаторът на входа и услугата при
/// запис. Написани три пъти, границите се разминават при първата поправка.
/// </summary>
public static class BundleRules
{
    /// <summary>
    /// Намалението е ЦЯЛО число от 0 до 100 — процент върху редовната цена
    /// (Р218). Нулата е валидна и значи „без намаление“: празното поле на
    /// формата става 0, не отказ.
    /// </summary>
    public static bool ValidenProcent(int procent) => procent is >= 0 and <= 100;

    /// <summary>До <see cref="CatalogLimits.ProduktiVBandal"/> продукта (Р219).</summary>
    public static bool VPredelaNaSastava(int broyProdukti) =>
        broyProdukti <= CatalogLimits.ProduktiVBandal;

    /// <summary>
    /// Публикуваният бъндъл иска поне един продукт (Р219): празен той не
    /// предлага нищо, а магазинът после би рисувал кутия без редове. Затова
    /// и изтриването на последния продукт връща публикувания в чернова.
    /// </summary>
    public static bool MozheDaBadePublikuvan(int broyProdukti) => broyProdukti >= 1;
}
