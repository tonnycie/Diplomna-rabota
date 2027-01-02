namespace Pero.Domain.Blog;

/// <summary>Таваните на блога (1.1). Дължините на колоните са оттук.</summary>
public static class BlogLimits
{
    public const int TitleMax = 200;

    public const int SlugMax = 200;

    public const int TermNameMax = 200;

    public const int TermDescriptionMax = 2000;

    /// <summary>Двеста хиляди знака HTML: дълга статия с колони е под петдесет.</summary>
    public const int ContentMax = 200_000;

    public const int CommentMin = 2;

    public const int CommentMax = 2000;

    public const int CommentNameMax = 60;

    public const int GalleryMin = 2;

    public const int GalleryMax = 12;

    /// <summary>Три нива: 0, 1 и 2. Блогът с повече нива е каталог, не блог.</summary>
    public const int CategoryDepth = 3;

    /// <summary>Същият текст от същия човек под същата статия в този срок е повторение (6.1).</summary>
    public static readonly TimeSpan CommentDuplicateWindow = TimeSpan.FromMinutes(10);

    /// <summary>Коментари на страница в магазина.</summary>
    public const int CommentsPageSize = 20;

    /// <summary>Статии на страница в `/blog` (5.1): друго число е 400.</summary>
    public static readonly IReadOnlyList<int> ListPageSizes = [6, 12, 24];

    public const int ListPageSizeDefault = 6;

    /// <summary>„Най-нови“ в лентата.</summary>
    public const int LatestCount = 5;

    /// <summary>„Свързани статии“ под статията.</summary>
    public const int RelatedCount = 3;
}
