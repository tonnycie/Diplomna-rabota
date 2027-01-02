using System.ComponentModel.DataAnnotations.Schema;
using Pero.Domain.Common;

namespace Pero.Domain.Blog;

/// <summary>Етикет на блога (решение 3): плосък, без родител.</summary>
public class BlogTag : BaseEntity, IAuditable
{
    public const string AuditType = "blog_tag";

    public string Name { get; set; } = string.Empty;

    public string Slug { get; set; } = string.Empty;

    public string? Description { get; set; }

    [NotMapped]
    public string AuditEntityType => AuditType;
}
