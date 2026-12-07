namespace Pero.Domain.Common;

/// <summary>
/// Именувани политики за достъп. Контролерът казва КАКВО пази („каталог“,
/// „поръчки“), не КОЙ има право. Промяната на правата на дадена роля после е
/// на едно място — тук — вместо в десетки атрибута по контролерите.
/// </summary>
public static class Policies
{
    /// <summary>Потребители, роли, настройки на сайта, дневник на действията.</summary>
    public const string Admin = "policy.admin";

    /// <summary>Продукти, категории, атрибути, марки, медийна библиотека.</summary>
    public const string Catalog = "policy.catalog";

    /// <summary>Поръчки, склад, клиенти.</summary>
    public const string Orders = "policy.orders";

    /// <summary>Страници, блог, менюта.</summary>
    public const string Content = "policy.content";

    /// <summary>
    /// Медийната библиотека: гледане, качване и описване. Обединението на
    /// „каталог“ и „съдържание“, защото снимки искат и двете страни —
    /// продуктът и блог статията. Изтриването остава под „каталог“: то маха
    /// файла за всички, включително от страници, които редакторът не вижда.
    ///
    /// Отделна политика, а не два атрибута: два `[Authorize]` се натрупват
    /// с „И“, а тук трябва „ИЛИ“.
    /// </summary>
    public const string Media = "policy.media";

    public static readonly string[] All = [Admin, Catalog, Orders, Content, Media];

    /// <summary>
    /// Кои роли удовлетворяват всяка политика. Това е единственото място,
    /// където се казва; и регистрацията в Program.cs, и проверката
    /// в /api/auth/permissions четат оттук, за да не могат да се разминат.
    /// Разпределението е по т. 1.1 от документа с функционалности:
    /// администратор — пълен достъп, управител — продукти и поръчки,
    /// редактор — само съдържание.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, string[]> RolesByPolicy =
        new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            [Admin] = [Roles.Administrator],
            [Catalog] = [Roles.Administrator, Roles.Manager],
            [Orders] = [Roles.Administrator, Roles.Manager],
            [Content] = [Roles.Administrator, Roles.Editor],
            [Media] = [Roles.Administrator, Roles.Manager, Roles.Editor],
        };
}
