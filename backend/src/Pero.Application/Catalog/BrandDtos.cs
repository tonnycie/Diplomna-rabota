namespace Pero.Application.Catalog;

/// <summary>
/// Ред в таблицата с марки. `Depth` е за отстъпа на името (0 или 1 — марките
/// стигат до две нива); `ProductCount` брои УНИКАЛНИТЕ продукти на марката и
/// подмарките ѝ, по двете връзки, без кошчето (вж. бележките). Снимката е ид
/// към библиотеката — панелът строи `/media/{id}/thumb` сам.
/// </summary>
public record BrandListItem(
    Guid Id,
    Guid? ParentId,
    string Name,
    string Slug,
    int Depth,
    string? ShortDescription,
    Guid? LogoMediaAssetId,
    int SortOrder,
    bool IsActive,
    int SeriesCount,
    int ProductCount,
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

/// <summary>
/// Ред „въпрос–отговор“ от ЧЗВ блока — и в заявките, и в детайла. Без ид
/// нарочно: списъкът е кратък, пише се винаги цял и редът му е подредбата.
/// </summary>
public record BrandFaqRow(string Question, string Answer);

public record BrandDetail(
    Guid Id,
    Guid? ParentId,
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
    IReadOnlyList<SeriesListItem> Series,
    string? BottomDescription,
    string? FaqTitle,
    Guid? BannerMediaAssetId,
    IReadOnlyList<BrandFaqRow> Faqs);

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
    bool IsActive = true,
    Guid? ParentId = null,
    string? BottomDescription = null,
    string? FaqTitle = null,
    Guid? BannerMediaAssetId = null,
    IReadOnlyList<BrandFaqRow>? Faqs = null);

/// <summary>
/// Промяна. Празен `Slug` значи „остави стария“ — преименуване не бива тихо
/// да сменя адреса. `SortOrder` е тук, защото марките нямат влачене: редът им
/// се задава с число в таблицата. Празен значи „остави както е“ — иначе PUT
/// без това поле мести марката на първо място, без някой да го е искал.
///
/// `ParentId` е тук, за разлика от категориите (отделен move): марките нямат
/// пътища на поддърво, родителят е едно поле с валидация. `Faqs` null се чете
/// като празен списък: PUT заменя всичко, а панелът винаги праща пълния
/// списък — „остави старите“ семантика би направила изтриването на последния
/// ред невъзможно.
/// </summary>
public record BrandUpdateRequest(
    string Name,
    string? Slug,
    string? Description,
    string? MetaTitle,
    string? MetaDescription,
    Guid? LogoMediaAssetId,
    int? SortOrder,
    bool IsActive,
    Guid? ParentId = null,
    string? BottomDescription = null,
    string? FaqTitle = null,
    Guid? BannerMediaAssetId = null,
    IReadOnlyList<BrandFaqRow>? Faqs = null);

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
    public const string Count = "count";
    public const string CreatedAt = "createdAt";

    public static readonly string[] All = [Name, Slug, SortOrder, Series, Count, CreatedAt];
}

/// <summary>Масово действие върху списък марки.</summary>
public record BrandBulkRequest(string Action, IReadOnlyList<Guid> Ids);

/// <summary>Пропуснат ред от масово действие — с причината, на български.</summary>
public record BrandBulkSkipped(Guid Id, string Name, string Reason);

/// <summary>
/// Отчетът на масовото действие: колко минаха и кой ред защо е пропуснат.
/// Нарочно 200, не 409: частичният успех е очакваният изход, а панелът
/// показва отчета, не грешка.
/// </summary>
public record BrandBulkResult(int Succeeded, IReadOnlyList<BrandBulkSkipped> Skipped);

/// <summary>
/// Трите масови действия — марките нямат меню-флаг, затова са три, не пет.
/// Низове като при категориите: четат се в тялото на заявката и в кода на
/// панела еднакво.
/// </summary>
public static class BrandBulkActions
{
    public const string Delete = "iztriy";
    public const string Hide = "skriy";
    public const string Show = "pokazhi";

    public static readonly string[] All = [Delete, Hide, Show];
}
