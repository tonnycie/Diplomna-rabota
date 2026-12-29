namespace Pero.Application.Catalog;

/// <summary>
/// Възел от дървото. Носи и децата си, защото дървото се връща наведнъж —
/// десетки възли, едно четене, нула N+1.
///
/// Брой продукти няма нарочно: продуктите идват в Етап 5 и дотогава полето би
/// било нула навсякъде, тоест панелът би рисувал колона от нули.
/// </summary>
public record CategoryNode(
    Guid Id,
    Guid? ParentId,
    string Name,
    string Slug,
    int Depth,
    int SortOrder,
    bool IsActive,
    bool ShowInMenu,
    Guid? ImageMediaAssetId,
    IReadOnlyList<CategoryNode> Children);

/// <summary>Звено от трохите. Пътят до корена, без описания и флагове.</summary>
public record CategoryBreadcrumb(Guid Id, string Name, string Slug);

/// <summary>
/// Ред „въпрос–отговор“ от ЧЗВ блока — и в заявките, и в детайла. Без ид
/// нарочно: списъкът е кратък, пише се винаги цял и редът му е подредбата.
/// </summary>
public record CategoryFaqRow(string Question, string Answer);

/// <summary>
/// Детайл за екрана на една категория. `Breadcrumbs` върви от корена до
/// самата нея включително; `Children` са само преките деца, без техните —
/// екранът ги зарежда при разгъване или ги взима от цялото дърво.
/// </summary>
public record CategoryDetail(
    Guid Id,
    Guid? ParentId,
    string Name,
    string Slug,
    string Path,
    int Depth,
    string? Description,
    string? MetaTitle,
    string? MetaDescription,
    Guid? ImageMediaAssetId,
    int SortOrder,
    bool IsActive,
    bool ShowInMenu,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt,
    IReadOnlyList<CategoryBreadcrumb> Breadcrumbs,
    IReadOnlyList<CategoryNode> Children,
    string? BottomDescription,
    string? FaqTitle,
    Guid? BannerMediaAssetId,
    string? DefaultSort,
    IReadOnlyList<CategoryFaqRow> Faqs);

/// <summary>
/// Нова категория. `Slug` е по избор: празно значи „извади го от името“ —
/// така панелът не задължава човека да транслитерира сам.
/// </summary>
public record CategoryCreateRequest(
    Guid? ParentId,
    string Name,
    string? Slug,
    string? Description,
    string? MetaTitle,
    string? MetaDescription,
    Guid? ImageMediaAssetId,
    bool IsActive = true,
    bool ShowInMenu = true,
    string? BottomDescription = null,
    string? FaqTitle = null,
    Guid? BannerMediaAssetId = null,
    string? DefaultSort = null,
    IReadOnlyList<CategoryFaqRow>? Faqs = null);

/// <summary>
/// Промяна. Празен `Slug` значи „остави стария“, а НЕ „извади го пак от
/// името“: преименуване не бива тихо да сменя адреса, защото адресът вече е
/// в индекса на търсачките. Смяната на адрес е изрично действие и записва
/// 301 (решение Р23).
///
/// Родителят не е тук — преместването е отделна крайна точка, защото
/// обновява пътищата на цяло поддърво.
/// </summary>
/// <summary>
/// Новите полета важат и тук. `Faqs` null се чете като празен списък: PUT
/// заменя всичко, а панелът винаги праща пълния списък — „остави старите“
/// семантика би направила изтриването на последния ред невъзможно.
/// </summary>
public record CategoryUpdateRequest(
    string Name,
    string? Slug,
    string? Description,
    string? MetaTitle,
    string? MetaDescription,
    Guid? ImageMediaAssetId,
    bool IsActive,
    bool ShowInMenu,
    string? BottomDescription = null,
    string? FaqTitle = null,
    Guid? BannerMediaAssetId = null,
    string? DefaultSort = null,
    IReadOnlyList<CategoryFaqRow>? Faqs = null);

/// <summary>
/// Преместване. `ParentId` null значи „направи я корен“. `Position` е номерът
/// между новите братя; празно значи „най-отзад“.
/// </summary>
public record CategoryMoveRequest(Guid? ParentId, int? Position);

/// <summary>
/// Нова подредба на децата на един родител. Изброяват се всички деца, в
/// желания ред; частична подредба се отказва, защото би оставила дупки и два
/// възела с един номер.
/// </summary>
public record CategoryReorderRequest(Guid? ParentId, IReadOnlyList<Guid> Ids);

/// <summary>
/// Ред от табличния изглед на категориите (стил WooCommerce). `Depth` е за
/// отстъпа на името; `ProductCount` брои УНИКАЛНИТЕ продукти на категорията
/// и цялото ѝ поддърво, по двете връзки, без кошчето (вж. бележките).
/// Снимката е ид към библиотеката — панелът строи `/media/{id}/thumb` сам.
/// </summary>
public record CategoryTableRow(
    Guid Id,
    Guid? ParentId,
    string Name,
    string Slug,
    int Depth,
    string? ShortDescription,
    Guid? ImageMediaAssetId,
    bool IsActive,
    bool ShowInMenu,
    int ProductCount);

/// <summary>
/// Заявка за таблицата. Празна подредба значи редът на дървото (с отстъпи);
/// търсене или подредба по колона дават плосък списък.
/// </summary>
public class CategoryTableQuery
{
    /// <summary>Търси в името и в адреса, без значение на регистъра.</summary>
    public string? Search { get; set; }

    /// <summary>Поле от <see cref="CategoryTableSortFields"/>; празно = дървото.</summary>
    public string? Sort { get; set; }

    public bool Desc { get; set; }

    public int Page { get; set; } = 1;

    public int PageSize { get; set; } = 25;
}

/// <summary>Позволените подредби — списък, не свободен низ (като марките).</summary>
public static class CategoryTableSortFields
{
    public const string Name = "name";
    public const string Slug = "slug";
    public const string Count = "count";

    public static readonly string[] All = [Name, Slug, Count];
}

/// <summary>Масово действие върху списък категории.</summary>
public record CategoryBulkRequest(string Action, IReadOnlyList<Guid> Ids);

/// <summary>Пропуснат ред от масово действие — с причината, на български.</summary>
public record CategoryBulkSkipped(Guid Id, string Name, string Reason);

/// <summary>
/// Отчетът на масовото действие: колко минаха и кой ред защо е пропуснат.
/// Нарочно 200, не 409: частичният успех е очакваният изход, а панелът
/// показва отчета, не грешка.
/// </summary>
public record CategoryBulkResult(int Succeeded, IReadOnlyList<CategoryBulkSkipped> Skipped);

/// <summary>
/// Петте масови действия. Низове като ключовете на
/// <see cref="Pero.Domain.Catalog.CatalogSort"/> — четат се в тялото на
/// заявката и в кода на панела еднакво.
/// </summary>
public static class CategoryBulkActions
{
    public const string Delete = "iztriy";
    public const string Hide = "skriy";
    public const string Show = "pokazhi";
    public const string AddToMenu = "v-menyuto";
    public const string RemoveFromMenu = "ot-menyuto";

    public static readonly string[] All = [Delete, Hide, Show, AddToMenu, RemoveFromMenu];
}
