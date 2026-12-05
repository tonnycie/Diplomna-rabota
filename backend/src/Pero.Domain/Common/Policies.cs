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

    public static readonly string[] All = [Admin, Catalog, Orders, Content];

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
        };
}
