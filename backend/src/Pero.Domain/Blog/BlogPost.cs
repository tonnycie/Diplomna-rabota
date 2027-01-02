using System.ComponentModel.DataAnnotations.Schema;
using Pero.Domain.Common;
using Pero.Domain.Identity;

namespace Pero.Domain.Blog;

/// <summary>
/// Публикация в блога (задача „Блог“). Текстът е HTML, минал през
/// <see cref="HtmlSanitizer.CleanBlog"/>: каквото редакторът на статията
/// произвежда, това се пази.
///
/// Цената в блока „Продукт“ НЕ е тук (решение 7): в текста стои само ид-то, а
/// цената и видимостта се четат от продукта при показване.
/// </summary>
public class BlogPost : BaseEntity, IAuditable
{
    public const string AuditType = "blog_post";

    public string Title { get; set; } = string.Empty;

    /// <summary>Адресът в магазина: `/blog/{Slug}`. Уникален в базата.</summary>
    public string Slug { get; set; } = string.Empty;

    public string ContentHtml { get; set; } = string.Empty;

    public BlogPostStatus Status { get; set; } = BlogPostStatus.Draft;

    /// <summary>
    /// Първото публикуване (решение 4). Слага се веднъж и не се мести: по нея
    /// се решава 410 или 404 и дали смяната на адреса пише пренасочване.
    /// </summary>
    public DateTimeOffset? PublishedAt { get; set; }

    /// <summary>Часът на насрочването. Всяка смяна на статус освен насрочването го чисти.</summary>
    public DateTimeOffset? ScheduledFor { get; set; }

    /// <summary>Авторът (решение 10). `Restrict`: потребител с публикации не се трие.</summary>
    public Guid AuthorId { get; set; }

    public AppUser? Author { get; set; }

    /// <summary>Картинката на публикацията. Без чужд ключ, както навсякъде към медията.</summary>
    public Guid? FeaturedImageMediaAssetId { get; set; }

    /// <summary>„Разреши коментари“. Изключено: старите остават, нови не се приемат.</summary>
    public bool CommentsEnabled { get; set; } = true;

    /// <summary>Шаблонът в магазина (решение 2). Старите статии са „Стандартен“ (M0038).</summary>
    public BlogTemplate Template { get; set; } = BlogTemplate.Standard;

    public ICollection<BlogPostCategory> Categories { get; set; } = [];

    public ICollection<BlogPostTag> Tags { get; set; } = [];

    public ICollection<BlogComment> Comments { get; set; } = [];

    [NotMapped]
    public string AuditEntityType => AuditType;
}
