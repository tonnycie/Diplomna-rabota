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

    public static string Category(string slug) => CategoryPrefix + slug;
}
