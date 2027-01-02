namespace Pero.Application.Blog;

/// <summary>Категория в таблицата: в реда на дървото, с нивото си (2.2).</summary>
public record BlogCategoryRow(
    Guid Id,
    Guid? ParentId,
    string Name,
    string Slug,
    string? Description,
    int Depth,
    int PostsCount);

public record BlogCategoryRequest(string Name, string? Slug, string? Description, Guid? ParentId);

/// <summary>`GET /api/blog/tags` — на страници, с търсене по име.</summary>
public class BlogTagQuery
{
    public string? Search { get; set; }

    public int Page { get; set; } = 1;

    public int PageSize { get; set; } = 20;
}

public record BlogTagRow(Guid Id, string Name, string Slug, string? Description, int PostsCount);

public record BlogTagRequest(string Name, string? Slug, string? Description);

/// <summary>Етикет за отметките в лентата на публикацията.</summary>
public record BlogTermOption(Guid Id, string Name);
