namespace Pero.Api.Navigation;

public record MenuColumn(string Title, IReadOnlyList<string> Items);

public record MenuCard(string Name);

public record MenuSpot(
    string Tag,
    string? Badge,
    string Name,
    string Price,
    string? OldPrice,
    string Cta);

public record MenuPromo(string Tag, string Cta);

public record MenuEntry(
    string Id,
    string Label,
    bool IsCurrent,
    bool IsMarked,
    IReadOnlyList<MenuColumn> Columns,
    IReadOnlyList<string> Quick,
    IReadOnlyList<MenuCard> Cards,
    MenuSpot? Spot,
    MenuPromo? Promo,
    string? AllLabel)
{
    /// <summary>
    /// Панел се строи само когато има какво да покаже. Останалите категории са
    /// плоски връзки направо към категорийната страница — решението от 15.11.
    /// </summary>
    public bool HasPanel =>
        Cards.Count > 0
        || Columns.Count > 0
        || Promo is not null
        || Quick.Count > 0
        || AllLabel is not null;
}