namespace Pero.Domain.Blog;

/// <summary>Кой е написал статията, както го вижда магазинът (5.1).</summary>
public static class BlogAuthor
{
    /// <summary>
    /// Пълното име, а без него името на магазина. Потребителското име никога
    /// (решение 14): то често е първата част на имейла, а служителят влиза с него.
    /// </summary>
    public static string ImeVMagazina(string? firstName, string? lastName, string magazin)
    {
        var ime = string.Join(' ', new[] { firstName, lastName }
            .Select(chast => chast?.Trim())
            .Where(chast => !string.IsNullOrEmpty(chast)));

        return ime.Length > 0 ? ime : magazin;
    }

    /// <summary>
    /// Името в панела (2.1): пълното, а без него потребителското — там го чете
    /// служител, който знае кой е кой. В магазина никога (решение 14).
    /// </summary>
    public static string ImeVPanela(string? firstName, string? lastName, string? userName)
    {
        var palno = string.Join(' ', new[] { firstName, lastName }
            .Select(chast => chast?.Trim())
            .Where(chast => !string.IsNullOrEmpty(chast)));

        return palno.Length > 0 ? palno : userName ?? string.Empty;
    }
}
