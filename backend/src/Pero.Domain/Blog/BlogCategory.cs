using System.ComponentModel.DataAnnotations.Schema;
using Pero.Domain.Common;

namespace Pero.Domain.Blog;

/// <summary>
/// Категория на блога (решения 3 и 11). Отделна от продуктовата: иначе
/// „Новини“ би излязло в менюто на магазина. Има родител; изтриването винаги
/// минава — разкача се от публикациите, а подкатегориите се качват едно ниво.
/// </summary>
public class BlogCategory : BaseEntity, IAuditable
{
    public const string AuditType = "blog_category";

    public string Name { get; set; } = string.Empty;

    public string Slug { get; set; } = string.Empty;

    public string? Description { get; set; }

    public Guid? ParentId { get; set; }

    public BlogCategory? Parent { get; set; }

    [NotMapped]
    public string AuditEntityType => AuditType;
}
