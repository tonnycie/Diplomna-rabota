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
    IReadOnlyList<CategoryNode> Children);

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
    bool ShowInMenu = true);

/// <summary>
/// Промяна. Празен `Slug` значи „остави стария“, а НЕ „извади го пак от
/// името“: преименуване не бива тихо да сменя адреса, защото адресът вече е
/// в индекса на търсачките. Смяната на адрес е изрично действие и записва
/// 301 (решение Р23).
///
/// Родителят не е тук — преместването е отделна крайна точка, защото
/// обновява пътищата на цяло поддърво.
/// </summary>
public record CategoryUpdateRequest(
    string Name,
    string? Slug,
    string? Description,
    string? MetaTitle,
    string? MetaDescription,
    Guid? ImageMediaAssetId,
    bool IsActive,
    bool ShowInMenu);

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
