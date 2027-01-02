using Pero.Domain.Catalog;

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

    public const string TagPrefix = "/podaraci/";

    public const string ProductPrefix = "/produkt/";

    /// <summary>Блогът (задача „Блог“): списъкът и всяка статия под него.</summary>
    public const string Blog = "/blog";

    public const string BlogPostPrefix = "/blog/";

    public static string Category(string slug) => CategoryPrefix + slug;

    /// <summary>
    /// Адресът на статията: плосък, без категорията в него — по същата причина
    /// като продукта. Пренасочването при смяна на краткото име пази точно него.
    /// </summary>
    public static string BlogPost(string slug) => BlogPostPrefix + slug;

    /// <summary>
    /// Категорията на блога няма своя страница (2.2): тя е филтър на списъка.
    /// Връзката в лентата, на картата и в трохите е една и съща.
    /// </summary>
    public static string BlogCategory(string slug) => $"{Blog}?kategoriya={Uri.EscapeDataString(slug)}";

    /// <summary>Етикетът на блога — също филтър на списъка.</summary>
    public static string BlogTag(string slug) => $"{Blog}?etiket={Uri.EscapeDataString(slug)}";

    public static string Brand(string slug) => BrandPrefix + slug;

    /// <summary>
    /// Адресът на продукта е плосък: `/produkt/<slug>`, без категорията в
    /// него. Проучването иска трохите да показват каталожна пътека, но
    /// адресът не бива да я носи — продукт, преместен в друга категория, инак
    /// сменя адреса си без причина и трупа пренасочвания при всяко
    /// пренареждане на дървото.
    /// </summary>
    public static string Product(string slug) => ProductPrefix + slug;

    /// <summary>
    /// Адресът на серията съдържа адреса на марката: „Sonnet“ сам не значи
    /// нищо. Оттук следва и че смяната на адрес на марка променя адресите на
    /// всичките ѝ серии.
    /// </summary>
    public static string Series(string brandSlug, string seriesSlug) =>
        BrandPrefix + brandSlug + "/" + seriesSlug;

    /// <summary>
    /// Адресът на тага, или null за свободните етикети: те са за вътрешна
    /// употреба и нямат страница, значи няма и какво да се пренасочва.
    ///
    /// Адресът носи вида, защото slug-ът е уникален само в рамките на вида:
    /// „Коледа“ може да е и повод, и свободен етикет с друго значение.
    /// </summary>
    public static string? Tag(TagKind kind, string slug) =>
        OtrezakNaVida(kind) is { } otrezak
            ? TagPrefix + otrezak + "/" + slug
            : null;

    /// <summary>
    /// Отрезъкът на вида в адреса. Етап 7 строи маршрутите на витрината
    /// оттук, а не от свои низове — иначе пренасочванията, записани от днес,
    /// ще сочат към адреси, които никой не сервира.
    /// </summary>
    public static string? OtrezakNaVida(TagKind kind) => kind switch
    {
        TagKind.Occasion => "povod",
        TagKind.Recipient => "poluchatel",
        TagKind.Profession => "profesiya",
        _ => null,
    };
}
