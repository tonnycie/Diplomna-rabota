namespace Pero.Domain.Blog;

/// <summary>Публикация с етикет. Съставен ключ; двете страни падат с каскада.</summary>
public class BlogPostTag
{
    public Guid BlogPostId { get; set; }

    public BlogPost? BlogPost { get; set; }

    public Guid BlogTagId { get; set; }

    public BlogTag? BlogTag { get; set; }
}
