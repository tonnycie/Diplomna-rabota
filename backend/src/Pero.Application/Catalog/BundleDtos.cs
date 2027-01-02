namespace Pero.Application.Catalog;

// --- Списъкът ---------------------------------------------------------------

/// <summary>Продукт в списъчна колона: само колкото да се напише името.</summary>
public record BundleProductRef(Guid Id, string Name);

/// <summary>
/// Ред в списъка на мениджъра (И2): двете списъчни колони носят само имена —
/// за таблицата толкова стига, а продуктите със снимки и цени идват от
/// подробния запис.
/// </summary>
public record BundleListItem(
    Guid Id,
    string Title,
    string Status,
    DateTimeOffset CreatedAt,

    // Основният процент — колоната „Намаление“ (И2).
    int PrimaryDiscountPercent,

    // „Закачен към“ — закачанията: продуктите, показващи този бъндъл.
    IReadOnlyList<BundleProductRef> Containing,

    // „Бъндълът включва“ — съставът.
    IReadOnlyList<BundleProductRef> Includes);

/// <summary>
/// Броячите на лентата „Всички · Публикувани · Чернови“. Смятат се на
/// сървъра, БЕЗ филтъра по състояние (както при „Продукти“): лентата показва
/// цялото, а филтърът цеди само редовете.
/// </summary>
public record BundleCounts(int All, int Published, int Draft);

public record BundleListResult(
    IReadOnlyList<BundleListItem> Items,
    int Total,
    BundleCounts Counts);

public class BundleQuery
{
    /// <summary>Търси в заглавието.</summary>
    public string? Search { get; set; }

    /// <summary>Празно значи всички; иначе стойност от <c>BundleStatus</c>.</summary>
    public string? Status { get; set; }

    /// <summary>„title“ или „date“. Празно значи „date“.</summary>
    public string? Sort { get; set; }

    /// <summary>
    /// Празно значи подразбирането на полето: датата низходящо (най-новият
    /// отгоре), заглавието възходящо.
    /// </summary>
    public bool? Desc { get; set; }

    public int Page { get; set; } = 1;

    public int PageSize { get; set; } = 25;
}

public static class BundleSortFields
{
    public const string Title = "title";
    public const string Date = "date";

    public static readonly string[] All = [Title, Date];
}

// --- Подробният запис --------------------------------------------------------

/// <summary>
/// Ред от състава, както го рисуват табът и формата: снимка, име, редовна
/// цена и намалението. Цената и миниатюрата идват по същия път като при
/// съвместимостта (<see cref="CompatibleProductItem"/>) — без близнак.
/// </summary>
public record BundleItemDetail(
    Guid ProductId,
    string Name,
    string Status,
    string? ThumbUrl,
    decimal? RegularPrice,
    int DiscountPercent,
    int SortOrder);

/// <summary>Целият бъндъл: настройките и съставът по <c>SortOrder</c>.</summary>
public record BundleDetail(
    Guid Id,
    string Title,
    string Status,
    int PrimaryDiscountPercent,
    bool AllowCustomize,
    bool DefaultChecked,
    bool HideOutOfStock,
    DateTimeOffset CreatedAt,
    IReadOnlyList<BundleItemDetail> Items);

// --- Записът ------------------------------------------------------------------

/// <summary>Ред от състава в заявката. Мястото е позицията в списъка.</summary>
public record BundleItemInput(Guid ProductId, int DiscountPercent);

/// <summary>
/// Целият бъндъл наведнъж, както при галерията: редът на <c>Items</c> става
/// <c>SortOrder</c>, а записът е разликов — наличен ред се обновява на място.
/// </summary>
public record BundleInput(
    string Title,
    string Status,
    int PrimaryDiscountPercent,
    bool AllowCustomize,
    bool DefaultChecked,
    bool HideOutOfStock,
    IReadOnlyList<BundleItemInput> Items);

// --- Табът на продукта ---------------------------------------------------------

/// <summary>
/// Закачанията на продукта наведнъж (Р220): редът на ид-тата е редът в таба.
/// </summary>
public record ProductBundlesRequest(IReadOnlyList<Guid> BundleIds);
