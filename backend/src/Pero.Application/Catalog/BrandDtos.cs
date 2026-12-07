namespace Pero.Application.Catalog;

/// <summary>Ред в таблицата с марки.</summary>
public record BrandListItem(
    Guid Id,
    string Name,
    string Slug,
    Guid? LogoMediaAssetId,
    int SortOrder,
    bool IsActive,
    int SeriesCount,
    DateTimeOffset CreatedAt);

/// <summary>Ред в списъка със серии — и в таблицата, и под марката.</summary>
public record SeriesListItem(
    Guid Id,
    Guid BrandId,
    string Name,
    string Slug,
    Guid? ImageMediaAssetId,
    int SortOrder,
    bool IsActive,
    DateTimeOffset CreatedAt);

public record BrandDetail(
    Guid Id,
    string Name,
    string Slug,
    string? Description,
    string? MetaTitle,
    string? MetaDescription,
    Guid? LogoMediaAssetId,
    int SortOrder,
    bool IsActive,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt,
    IReadOnlyList<SeriesListItem> Series);

/// <summary>
/// Детайл на серия. Носи и името с адреса на марката: екранът показва
/// „Parker · Sonnet“, а публичният адрес се строи от двата адреса.
/// </summary>
public record SeriesDetail(
    Guid Id,
    Guid BrandId,
    string BrandName,
    string BrandSlug,
    string Name,
    string Slug,
    string? Description,
    string? MetaTitle,
    string? MetaDescription,
    Guid? ImageMediaAssetId,
    int SortOrder,
    bool IsActive,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt);

public record BrandCreateRequest(
    string Name,
    string? Slug,
    string? Description,
    string? MetaTitle,
    string? MetaDescription,
    Guid? LogoMediaAssetId,
    bool IsActive = true);

/// <summary>
/// Промяна. Празен `Slug` значи „остави стария“ — преименуване не бива тихо
/// да сменя адреса. `SortOrder` е тук, защото марките нямат влачене: редът им
/// се задава с число в таблицата. Празен значи „остави както е“ — иначе PUT
/// без това поле мести марката на първо място, без някой да го е искал.
/// </summary>
public record BrandUpdateRequest(
    string Name,
    string? Slug,
    string? Description,
    string? MetaTitle,
    string? MetaDescription,
    Guid? LogoMediaAssetId,
    int? SortOrder,
    bool IsActive);

public record SeriesCreateRequest(
    string Name,
    string? Slug,
    string? Description,
    string? MetaTitle,
    string? MetaDescription,
    Guid? ImageMediaAssetId,
    bool IsActive = true);

/// <summary>
/// Промяна на серия. Марката я няма нарочно: серия не се мести между марки —
/// „Sonnet“ на Waterman не е същата серия, а нова. Преместване би изисквало и
/// пренасочване на адреса, и пренареждане под двете марки, за да опише нещо,
/// което в действителност не се случва.
/// </summary>
public record SeriesUpdateRequest(
    string Name,
    string? Slug,
    string? Description,
    string? MetaTitle,
    string? MetaDescription,
    Guid? ImageMediaAssetId,
    int? SortOrder,
    bool IsActive);

/// <summary>
/// Заявка за таблицата с марки. Подредбата е по сървъра (дълг от Етап 2):
/// марките и таговете са първите таблици, които ще минат една страница,
/// а подредба само в браузъра подрежда САМО видимата страница.
/// </summary>
public class BrandQuery
{
    /// <summary>Търси в името и в адреса.</summary>
    public string? Search { get; set; }

    public bool? IsActive { get; set; }

    /// <summary>
    /// Поле за подредба — една от стойностите в <see cref="BrandSortFields"/>.
    /// Празно значи ръчната подредба (`SortOrder`).
    /// </summary>
    public string? Sort { get; set; }

    public bool Desc { get; set; }

    public int Page { get; set; } = 1;

    public int PageSize { get; set; } = 25;
}

/// <summary>
/// Позволените полета за подредба. Списък, не свободен низ: `ORDER BY`, сглобен
/// от каквото дойде по мрежата, е или грешка при непознато поле, или заявка
/// по неиндексирана колона.
/// </summary>
public static class BrandSortFields
{
    public const string Name = "name";
    public const string Slug = "slug";
    public const string SortOrder = "sortOrder";
    public const string Series = "series";
    public const string CreatedAt = "createdAt";

    public static readonly string[] All = [Name, Slug, SortOrder, Series, CreatedAt];
}
