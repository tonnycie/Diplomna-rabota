using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pero.Api.Navigation;
using Pero.Application.Catalog;

namespace Pero.Api.Controllers;

[Route("api/navigation")]
public class NavigationController : ApiControllerBase
{
    private readonly ICategoryService _kategorii;

    public NavigationController(ICategoryService kategorii)
    {
        _kategorii = kategorii;
    }

    /// <summary>
    /// Менюто на витрината. До Етап 3 идваше от структура в кода, пренесена
    /// от макета; сега е дървото от базата. Формата на отговора е същата,
    /// затова компонентите на витрината не знаят разликата.
    ///
    /// Празно, докато няма нито една категория с „в менюто“ — това е вярното
    /// състояние на магазин без каталог, а не повод да се върне макет.
    /// </summary>
    [HttpGet("menu")]
    [AllowAnonymous]
    public async Task<IActionResult> Menu(CancellationToken cancellationToken)
    {
        var darvo = await _kategorii.GetMenuTreeAsync(cancellationToken);

        return Ok(darvo.Select(Vhod).ToList());
    }

    /// <summary>
    /// Категория → вход в менюто. Децата стават рубрики на панела, внуците —
    /// редове в тях: точно както мега менюто ги рисува.
    ///
    /// `Quick`, `Cards`, `Spot` и `Promo` остават празни: те са курирано
    /// съдържание — избрана оферта, подборка — а такова нещо в категорийното
    /// дърво няма. Редакторът на менюто идва по-късно; дотогава панелът
    /// показва структурата, не кампаниите.
    /// </summary>
    private static MenuEntry Vhod(CategoryNode vazel) => new(
        Id: vazel.Slug,
        Label: vazel.Name,
        IsCurrent: false,
        IsMarked: false,
        Columns: vazel.Children
            .Select(dete => new MenuColumn(
                dete.Name,
                dete.Children.Select(vnuk => vnuk.Name).ToList()))
            .ToList(),
        Quick: [],
        Cards: [],
        Spot: null,
        Promo: null,

        // Панел се строи само когато има какво да покаже (виж `HasPanel`).
        // Категория без деца остава плоска връзка — решението от 15.11.
        AllLabel: vazel.Children.Count > 0
            ? $"Виж всички {vazel.Name.ToLowerInvariant()}"
            : null);
}
