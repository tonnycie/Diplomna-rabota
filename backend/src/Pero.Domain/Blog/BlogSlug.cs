using Pero.Domain.Common;

namespace Pero.Domain.Blog;

/// <summary>Искан адрес: основата и дали е направена от заглавието (тогава заетият става `-2`).</summary>
public readonly record struct BlogSlugRequest(string Osnova, bool OtImeto);

/// <summary>
/// Наставката на зает адрес, направен от заглавието (решение 9): `-2`, `-3`…
/// Адрес, написан на ръка, не минава оттук — той се отказва с 409.
/// </summary>
public static class BlogSlug
{
    /// <summary>
    /// Основата с наставка, без да минава таванът и без тире преди наставката:
    /// отрязаната основа може да свършва с тире, а „pero--2“ изглежда като грешка.
    /// Първият номер е самата основа.
    /// </summary>
    /// <summary>
    /// Празно кратко име значи „направи го от заглавието“ (решение 9); написаното
    /// на ръка минава през същото правило за адрес, но не получава наставка.
    /// </summary>
    public static BlogSlugRequest Iskan(string? napisan, string ime) =>
        string.IsNullOrWhiteSpace(napisan)
            ? new BlogSlugRequest(Slug.Create(ime, BlogLimits.SlugMax), OtImeto: true)
            : new BlogSlugRequest(Slug.Create(napisan, BlogLimits.SlugMax), OtImeto: false);

    public static string SNastavka(string osnova, int nomer)
    {
        if (nomer <= 1)
        {
            return osnova.Length <= BlogLimits.SlugMax ? osnova : osnova[..BlogLimits.SlugMax].TrimEnd('-');
        }

        var nastavka = "-" + nomer.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var myasto = BlogLimits.SlugMax - nastavka.Length;
        var otryazana = osnova.Length <= myasto ? osnova : osnova[..myasto];

        return otryazana.TrimEnd('-') + nastavka;
    }
}
