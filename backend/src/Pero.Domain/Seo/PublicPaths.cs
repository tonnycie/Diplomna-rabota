namespace Pero.Domain.Seo;

/// <summary>
/// Публичните адреси на витрината. На едно място, защото `UrlRedirect` пази
/// точно тях: фронтендът строи същите низове (`CategoryNav`, `MegaMenu`,
/// `MobileDrawer`), и ако двете страни се разминат, пренасочването ще сочи
/// към адрес, който го няма.
/// </summary>
public static class PublicPaths
{
    public const string CategoryPrefix = "/kategoriya/";

    public const string BrandPrefix = "/marka/";

    public static string Category(string slug) => CategoryPrefix + slug;

    public static string Brand(string slug) => BrandPrefix + slug;

    /// <summary>
    /// Адресът на серията съдържа адреса на марката: „Sonnet“ сам не значи
    /// нищо. Оттук следва и че смяната на адрес на марка променя адресите на
    /// всичките ѝ серии.
    /// </summary>
    public static string Series(string brandSlug, string seriesSlug) =>
        BrandPrefix + brandSlug + "/" + seriesSlug;
}
