namespace Pero.Domain.Blog;

/// <summary>Публикация в категория. Съставен ключ; двете страни падат с каскада.</summary>
public class BlogPostCategory
{
    public Guid BlogPostId { get; set; }

    public BlogPost? BlogPost { get; set; }

    public Guid BlogCategoryId { get; set; }

    public BlogCategory? BlogCategory { get; set; }
}
