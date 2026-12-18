namespace Pero.Domain.Common;


public static class Roles
{
    public const string Administrator = "Администратор";
    public const string Manager = "Управител";
    public const string Editor = "Редактор";

    /// <summary>
    /// Клиентът (решение Р84). НЕ е в <see cref="All"/>: там са СЛУЖЕБНИТЕ
    /// роли и този набор пази списъка на потребителите, присвояването на роля
    /// и забраните от Етап 1. Клиентска роля, присвоена от панела, е безсмислено
    /// състояние — тя се дава само при регистрация от витрината.
    ///
    /// Отделна роля, а не „потребител без роля“: второто иска проверка „няма
    /// нито една роля“, която мълчи в деня, в който се появи пета роля.
    /// </summary>
    public const string Customer = "Клиент";

    /// <summary>
    /// Служебните роли — онези, които администраторът може да присвоява.
    /// Името `All` е заварено от Етап 1 и остава: смяната му би пипнала
    /// единайсет места заради едно по-точно име, а тук стои какво значи.
    /// </summary>
    public static readonly string[] All = [Administrator, Manager, Editor];

    /// <summary>
    /// Всички роли, които съществуват в базата — за сееда. Клиентската роля
    /// трябва да я има, за да може регистрацията да я присвои.
    /// </summary>
    public static readonly string[] Vsichki = [Administrator, Manager, Editor, Customer];
}
