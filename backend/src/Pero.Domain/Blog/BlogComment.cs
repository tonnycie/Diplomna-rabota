using Pero.Domain.Common;

namespace Pero.Domain.Blog;

/// <summary>
/// Коментар под статия (решение 12): само от влязъл човек, всеки чака
/// одобрение, отговорите са на едно ниво.
///
/// НЕ е `IAuditable` нарочно: текстът на клиента не бива да влиза в дневника,
/// защото записите там остават и след изтриване на профила. Смяната на
/// състояние и изтриването са изрични редове в дневника — без текста и без
/// името.
/// </summary>
public class BlogComment : BaseEntity
{
    /// <summary>Видът в изричните редове на дневника (6.1).</summary>
    public const string AuditType = "blog_comment";

    public Guid BlogPostId { get; set; }

    public BlogPost? BlogPost { get; set; }

    /// <summary>Горният коментар; отговорът на отговор се закача за същия горен.</summary>
    public Guid? ParentId { get; set; }

    public BlogComment? Parent { get; set; }

    /// <summary>Кой го е писал. `SetNull` при изтрит профил: коментарът остава.</summary>
    public Guid? UserId { get; set; }

    /// <summary>
    /// Името, което се вижда (решение 14): „Мария П.“ от профила, изписаното
    /// от човека, когато профилът няма собствено име, или името на служителя.
    /// Записва се в коментара, за да не зависи от по-късна смяна на профила.
    /// </summary>
    public string AuthorName { get; set; } = string.Empty;

    /// <summary>Отговор от името на магазина. По него се слага знакът — не по името.</summary>
    public bool IsShop { get; set; }

    /// <summary>Чист текст. Показва се екраниран; HTML не се приема за HTML никъде.</summary>
    public string Body { get; set; } = string.Empty;

    public BlogCommentStatus Status { get; set; } = BlogCommentStatus.Pending;

    public DateTimeOffset? ApprovedAt { get; set; }
}
