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
    /// Служител: всеки, който работи в панела. Обединението на „каталог“ и
    /// „съдържание“, защото едни и същи неща искат и двете страни — снимка
    /// иска и продуктът, и блог статията, а категория сочи и статията.
    ///
    /// Името беше „медия“ до Етап 5 (решение Р38). Отвори се още в Етап 3:
    /// щом политиката пази и категорийното дърво, и продуктите, и
    /// вариантите, „медия“ казва нещо, което вече не е вярно — а име, което
    /// не описва какво пази, е име, по което следващият ще сложи атрибут на
    /// грешно място.
    ///
    /// Какво ОСТАВА под „каталог“, не тук: всяка промяна и всяко изтриване.
    /// Изтриването на файл маха снимката за всички, включително от страници,
    /// които редакторът не вижда.
    ///
    /// Отделна политика, а не два атрибута: два `[Authorize]` се натрупват
    /// с „И“, а тук трябва „ИЛИ“.
    /// </summary>
    public const string Staff = "policy.staff";

    public static readonly string[] All = [Admin, Catalog, Orders, Content, Staff];

    /// <summary>
    /// Кои ВГРАДЕНИ роли удовлетворяват всяка политика. От задача
    /// „Потребители“ (решение 8) това е САМО източник за сееда: истината при
    /// заявка е таблицата `RolePolicies`, която политиките четат с кеш — така
    /// нова роля получава права без промяна по кода. Разпределението е по
    /// т. 1.1 от документа с функционалности: администратор — пълен достъп,
    /// управител — продукти и поръчки, редактор — само съдържание.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, string[]> RolesByPolicy =
        new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            [Admin] = [Roles.Administrator],
            [Catalog] = [Roles.Administrator, Roles.Manager],
            [Orders] = [Roles.Administrator, Roles.Manager],
            [Content] = [Roles.Administrator, Roles.Editor],
            [Staff] = [Roles.Administrator, Roles.Manager, Roles.Editor],
        };
}
