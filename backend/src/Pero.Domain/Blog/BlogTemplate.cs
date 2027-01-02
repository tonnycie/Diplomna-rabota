namespace Pero.Domain.Blog;

/// <summary>
/// Шаблонът на статията в магазина (довършване на блога, решение 2). Пази се
/// като низ; ново име се добавя най-отзад, както при статусите (Д16).
/// </summary>
public enum BlogTemplate
{
    /// <summary>Сегашният вид: текстът и лентата на блога вдясно. Всички стари статии.</summary>
    Standard,

    /// <summary>Без лента: всичко в една колона до 820 px в средата, картинката — на цялата ширина.</summary>
    Wide,
}

/// <summary>Името на шаблона в заявката и какво значи той за страницата.</summary>
public static class BlogTemplates
{
    /// <summary>Имената, които приема API-то — точно тези, в този вид.</summary>
    public static readonly string[] Imena = [nameof(BlogTemplate.Standard), nameof(BlogTemplate.Wide)];

    /// <summary>
    /// Шаблонът по името му, или `null` за непознато. Не е `Enum.TryParse`: той
    /// приема и числа, и малки букви (Д17) — а „1“ не е шаблон.
    /// </summary>
    public static BlogTemplate? Razberi(string? ime) => ime switch
    {
        nameof(BlogTemplate.Standard) => BlogTemplate.Standard,
        nameof(BlogTemplate.Wide) => BlogTemplate.Wide,
        _ => null,
    };

    /// <summary>Има ли страницата лентата на блога — само стандартният шаблон.</summary>
    public static bool SLenta(BlogTemplate shablon) => shablon == BlogTemplate.Standard;
}
