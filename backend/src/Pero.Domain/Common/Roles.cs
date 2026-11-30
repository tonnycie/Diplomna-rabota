namespace Pero.Domain.Common;


public static class Roles
{
    public const string Administrator = "Администратор";
    public const string Manager = "Управител";
    public const string Editor = "Редактор";

    public static readonly string[] All = [Administrator, Manager, Editor];
}