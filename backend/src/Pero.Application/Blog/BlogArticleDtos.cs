using Pero.Domain.Blog;

namespace Pero.Application.Blog;

/*
 * Блогът в магазина (5.1). Без вход: тук няма ид на човек, имейл и
 * потребителско име (решение 14) — авторът е само име.
 */

/// <summary>`GET /api/blog/articles` — филтрите работят заедно.</summary>
public class BlogArticleQuery
{
    public string? Search { get; set; }

    /// <summary>Кратко име на категория: хваща и подкатегориите.</summary>
    public string? Kategoriya { get; set; }

    /// <summary>Кратко име на етикет.</summary>
    public string? Etiket { get; set; }

    public int Page { get; set; } = 1;

    /// <summary>6, 12 или 24 (<see cref="BlogLimits.ListPageSizes"/>); друго е 400.</summary>
    public int PageSize { get; set; } = BlogLimits.ListPageSizeDefault;
}

/// <summary>Картинката на карта: алтернативният текст е от библиотеката.</summary>
public record BlogImage(Guid Id, string? Alt);

/// <summary>Картинката над статията: и надписът е от библиотеката („Надпис под снимката“).</summary>
public record BlogArticleImage(Guid Id, string? Alt, string? Caption);

/// <summary>Категория или етикет за връзка в магазина.</summary>
public record BlogTermLink(string Name, string Slug);

/// <summary>
/// Карта в списъка и в „Свързани статии“. `Category` е първата по реда на
/// дървото; без категория я няма.
/// </summary>
public record BlogArticleCard(
    string Title,
    string Url,
    string Excerpt,
    int ReadingMinutes,
    BlogImage? Image,
    string AuthorName,
    DateTimeOffset PublishedAt,
    BlogTermLink? Category,
    int CommentsCount);

/// <summary>Категория в лентата: `PostsCount` брои и подкатегориите, всяка статия веднъж.</summary>
public record BlogSidebarCategory(string Name, string Slug, int Depth, int PostsCount);

public record BlogLatestArticle(string Title, string Url, DateTimeOffset PublishedAt);

/// <summary>`GET /api/blog/sidebar`: еднаква за списъка и за статията.</summary>
public record BlogSidebar(IReadOnlyList<BlogSidebarCategory> Categories, IReadOnlyList<BlogLatestArticle> Latest);

/// <summary>Ред от „Съдържание на статията“: котвата, текстът, нивото (2 или 3).</summary>
public record BlogContentsItem(string Id, string Text, int Level);

/// <summary>
/// `GET /api/blog/articles/{slug}`. `ContentHtml` е готов (1.4): сървърната
/// страница и React го показват буква по буква еднакво. `UpdatedAt` е `null`,
/// когато не се пише (същият ден като публикуването или черновата).
/// </summary>
public record BlogArticlePage(
    string Title,
    string Url,
    string ContentHtml,
    IReadOnlyList<BlogContentsItem> Contents,
    int ReadingMinutes,
    BlogArticleImage? Image,
    string AuthorName,
    DateTimeOffset? PublishedAt,
    DateTimeOffset? UpdatedAt,
    bool IsPublished,
    IReadOnlyList<BlogTermLink> Categories,
    IReadOnlyList<BlogTermLink> Tags,
    bool CommentsEnabled,
    int CommentsCount,
    IReadOnlyList<BlogArticleCard> Related,

    // „Standard“ — с лентата на блога; „Wide“ — без нея (довършване, Етап 3).
    string Template);
