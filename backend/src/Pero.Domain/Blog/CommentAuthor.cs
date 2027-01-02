using System.Globalization;

namespace Pero.Domain.Blog;

/// <summary>
/// Името над коментара (решение 14): „Мария П.“. Потребителското име и имейлът
/// НИКОГА не влизат тук — потребителското име често е първата част на имейла,
/// а служителят влиза с него.
/// </summary>
public static class CommentAuthor
{
    /// <summary>
    /// Собственото и първата буква на фамилията; само собственото, ако фамилия
    /// няма; `null` без собствено име — тогава човекът пише име, което да се вижда.
    /// </summary>
    public static string? Ime(string? firstName, string? lastName)
    {
        var ime = firstName?.Trim();

        if (string.IsNullOrEmpty(ime))
        {
            return null;
        }

        var familiya = lastName?.Trim();

        if (!string.IsNullOrEmpty(familiya))
        {
            // Първата буква като знак, който човек вижда, не като половин двойка.
            var bukva = StringInfo.GetNextTextElement(familiya).ToUpper(CultureInfo.GetCultureInfo("bg-BG"));
            var nastavka = $" {bukva}.";
            var myasto = BlogLimits.CommentNameMax - nastavka.Length;

            return (ime.Length <= myasto ? ime : ime[..myasto].TrimEnd()) + nastavka;
        }

        return ime.Length <= BlogLimits.CommentNameMax ? ime : ime[..BlogLimits.CommentNameMax].TrimEnd();
    }

    /// <summary>
    /// Написаното име, когато профилът няма собствено (6.1): без излишното бяло
    /// (и новите редове), до 60 знака; `null`, ако не е написано нищо.
    /// </summary>
    public static string? OtZayavkata(string? ime)
    {
        var izchisteno = string.Join(' ', (ime ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

        if (izchisteno.Length == 0)
        {
            return null;
        }

        return izchisteno.Length <= BlogLimits.CommentNameMax
            ? izchisteno
            : izchisteno[..BlogLimits.CommentNameMax].TrimEnd();
    }
}
