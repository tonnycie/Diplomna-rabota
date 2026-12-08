namespace Pero.Application.Catalog;

/// <summary>Ред в таблицата с тагове.</summary>
public record TagListItem(
    Guid Id,
    string Kind,
    string Name,
    string Slug,
    Guid? ImageMediaAssetId,
    int SortOrder,
    bool IsActive,
    DateTimeOffset CreatedAt);

/// <summary>
/// Детайл на таг. `Url` е публичният адрес или null за свободните етикети —
/// екранът показва на кое място ще се види тагът, вместо човекът да го
/// отгатва от вида.
/// </summary>
public record TagDetail(
    Guid Id,
    string Kind,
    string Name,
    string Slug,
    string? Url,
    string? Description,
    string? MetaTitle,
    string? MetaDescription,
    Guid? ImageMediaAssetId,
    int SortOrder,
    bool IsActive,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt);

public record TagCreateRequest(
    string Kind,
    string Name,
    string? Slug,
    string? Description,
    string? MetaTitle,
    string? MetaDescription,
    Guid? ImageMediaAssetId,
    bool IsActive = true);

/// <summary>
/// Промяна. Видът е тук, защото сбъркан вид е поправима грешка: „за адвокат“,
/// сложено като повод, трябва да може да стане професия. Смяната на вид сменя
/// и адреса, значи записва пренасочване — както смяната на slug.
/// </summary>
public record TagUpdateRequest(
    string Kind,
    string Name,
    string? Slug,
    string? Description,
    string? MetaTitle,
    string? MetaDescription,
    Guid? ImageMediaAssetId,
    int? SortOrder,
    bool IsActive);

public class TagQuery
{
    /// <summary>Търси в името и в адреса.</summary>
    public string? Search { get; set; }

    /// <summary>Повод, получател, професия или свободен. Празно значи всички.</summary>
    public string? Kind { get; set; }

    public bool? IsActive { get; set; }

    public string? Sort { get; set; }

    public bool Desc { get; set; }

    public int Page { get; set; } = 1;

    public int PageSize { get; set; } = 25;
}

public static class TagSortFields
{
    public const string Name = "name";
    public const string Slug = "slug";
    public const string Kind = "kind";
    public const string SortOrder = "sortOrder";
    public const string CreatedAt = "createdAt";

    public static readonly string[] All = [Name, Slug, Kind, SortOrder, CreatedAt];
}
