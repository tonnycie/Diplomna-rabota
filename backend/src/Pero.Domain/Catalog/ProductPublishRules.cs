namespace Pero.Domain.Catalog;

/// <summary>
/// Какво липсва, за да бъде публикуван продуктът (решение Р42).
///
/// Чиста функция върху снимка от фактите, не заявка към базата: правилото се
/// тества без база и се чете на един екран. Услугата събира фактите и пита.
/// </summary>
public readonly record struct ProductPublishFacts(
    bool HasCategory,
    bool HasBrand,
    bool HasShortDescription,
    bool HasDescription,
    bool HasManufacturer,
    bool HasEuResponsible,
    int ImageCount,
    int ActiveVariantCount,
    int VariantsWithoutPrice,
    int VariantsWithoutSku);

/// <summary>Една липса: полето, за да го посочи панелът, и обяснението за човек.</summary>
public readonly record struct ProductPublishGap(string Field, string Message);

/// <summary>
/// Правилото за публикуване.
///
/// Проучването на продуктовата страница го иска така, с причина: „първите
/// четири [правни изисквания] са полета при създаване на продукт. Продукт с
/// непопълнени данни за производителя или без цена в двете валути не се
/// публикува. Това е по-надеждно от проверка след публикуване, защото
/// каталогът е голям и расте.“
///
/// Отказът ИЗБРОЯВА липсите. Общо „невалидно“ праща редактора да търси из
/// осем таба; списък го праща право на мястото.
///
/// Редът на връщане следва реда на табовете във формата — списъкът се чете
/// като маршрут, не като купчина.
/// </summary>
public static class ProductPublishRules
{
    public static IReadOnlyList<ProductPublishGap> Missing(ProductPublishFacts fakti)
    {
        var lipsi = new List<ProductPublishGap>();

        if (!fakti.HasCategory)
        {
            lipsi.Add(new ProductPublishGap(
                "categoryId",
                "Основна категория — от нея идват трохите и мястото в навигацията."));
        }

        if (!fakti.HasBrand)
        {
            lipsi.Add(new ProductPublishGap("brandId", "Марка."));
        }

        if (!fakti.HasShortDescription)
        {
            lipsi.Add(new ProductPublishGap(
                "shortDescription",
                "Кратко описание — акцентите в зоната на покупката."));
        }

        if (!fakti.HasDescription)
        {
            lipsi.Add(new ProductPublishGap(
                "description",
                "Пълно описание. Проучването иска уникален текст, не копиран от производителя."));
        }

        if (fakti.ImageCount == 0)
        {
            lipsi.Add(new ProductPublishGap(
                "images",
                "Поне една снимка. Проучването иска шест, с мащабна референция и близък план."));
        }

        if (fakti.ActiveVariantCount == 0)
        {
            lipsi.Add(new ProductPublishGap(
                "variants",
                "Поне един активен вариант — иначе няма какво да се купи."));
        }

        if (fakti.VariantsWithoutPrice > 0)
        {
            lipsi.Add(new ProductPublishGap(
                "variants",
                $"Цена над нула на всеки активен вариант ({fakti.VariantsWithoutPrice} без цена)."));
        }

        if (fakti.VariantsWithoutSku > 0)
        {
            lipsi.Add(new ProductPublishGap(
                "variants",
                $"Артикулен номер на всеки активен вариант ({fakti.VariantsWithoutSku} без SKU)."));
        }

        // Регламент (ЕС) 2023/988, чл. 19, в сила от 13.12.2024.
        if (!fakti.HasManufacturer)
        {
            lipsi.Add(new ProductPublishGap(
                "manufacturer",
                "Име и адрес на производителя — изисква се от GPSR, чл. 19."));
        }

        // Отговорното лице в ЕС се иска ВИНАГИ, а не само при производител
        // извън Съюза. Системата не може да знае къде е производителят, а
        // когато е в Съюза, той самият е отговорното лице — затова панелът
        // има бутон „същият като производителя“. Условие, което не може да се
        // провери, не е условие.
        if (!fakti.HasEuResponsible)
        {
            lipsi.Add(new ProductPublishGap(
                "euResponsible",
                "Отговорно лице в ЕС. Когато производителят е в Съюза, то е самият той."));
        }

        return lipsi;
    }

    /// <summary>Готов ли е продуктът. Същото питане, по-кратко.</summary>
    public static bool IsComplete(ProductPublishFacts fakti) => Missing(fakti).Count == 0;
}
