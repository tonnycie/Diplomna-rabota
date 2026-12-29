using System.Security.Cryptography;

namespace Pero.Domain.Feeds;

/// <summary>
/// Тайният ключ в адреса на фида. КРИПТОГРАФСКИ случаен —
/// <see cref="RandomNumberGenerator"/>, никога Guid.NewGuid: версия 4 GUID
/// има 122 случайни бита, но никъде не обещава непредсказуем генератор, а
/// версия 7 нарочно започва с времето. Ключ, който се налучква, е каталогът
/// на магазина за всекиго.
/// </summary>
public static class FeedToken
{
    /// <summary>32 байта ентропия → 43 URL-безопасни знака (base64url).</summary>
    private const int Baytove = 32;

    public static string Nov()
    {
        var sluchayni = RandomNumberGenerator.GetBytes(Baytove);

        // base64url: само букви, цифри, тире и долна черта — знакът влиза в
        // пътя на адреса без каквото и да е кодиране.
        return Convert.ToBase64String(sluchayni)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    /// <summary>
    /// Бърза проверка на формата, преди да се пита базата: грешен знак не е
    /// token и няма защо да стига до заявка.
    /// </summary>
    public static bool IzglezhdaValiden(string? token) =>
        token is { Length: >= 40 and <= Feed.TokenMaxLength }
        && token.All(znak => char.IsAsciiLetterOrDigit(znak) || znak is '-' or '_');
}
