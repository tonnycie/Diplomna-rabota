using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pero.Application.Catalog;
using Pero.Application.Common.Models;
using Pero.Domain.Common;

namespace Pero.Api.Controllers;

/// <summary>
/// Категорийното дърво (Ф2.1).
///
/// Четенето е под политика „медия“, тоест и редакторът: блог статия сочи към
/// категория, значи редакторът трябва да види дървото, за да избере. Писането
/// иска „каталог“ — атрибутът на метода се НАТРУПВА върху този на класа и
/// двата са „И“, което тук е точно каквото трябва, защото „каталог“ е
/// подмножество на „медия“.
/// </summary>
[Route("api/categories")]
[Authorize(Policy = Policies.Media)]
public class CategoriesController : ApiControllerBase
{
    private readonly ICategoryService _kategorii;

    public CategoriesController(ICategoryService kategorii)
    {
        _kategorii = kategorii;
    }

    /// <summary>
    /// Цялото дърво наведнъж. Категориите са десетки, а зареждане по нива
    /// прави N+1 точно там, където минава всяка страница на каталога.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> Tree(CancellationToken cancellationToken) =>
        Ok(await _kategorii.GetTreeAsync(cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken) =>
        Otgovor(await _kategorii.GetAsync(id, cancellationToken));

    [HttpPost]
    [Authorize(Policy = Policies.Catalog)]
    public async Task<IActionResult> Create(
        CategoryCreateRequest request,
        CancellationToken cancellationToken)
    {
        var rezultat = await _kategorii.CreateAsync(request, cancellationToken);

        if (!rezultat.Succeeded)
        {
            return Fail(Status(rezultat.Code), rezultat.Code, rezultat.Error);
        }

        return CreatedAtAction(nameof(Get), new { id = rezultat.Value!.Id }, rezultat.Value);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = Policies.Catalog)]
    public async Task<IActionResult> Update(
        Guid id,
        CategoryUpdateRequest request,
        CancellationToken cancellationToken) =>
        Otgovor(await _kategorii.UpdateAsync(id, request, cancellationToken));

    /// <summary>
    /// Преместване. Отделна точка от PUT, защото не е промяна на полета:
    /// обновява пътя и дълбочината на цялото поддърво и може да се откаже с
    /// 409, без нищо от останалите полета да е сбъркано.
    /// </summary>
    [HttpPost("{id:guid}/move")]
    [Authorize(Policy = Policies.Catalog)]
    public async Task<IActionResult> Move(
        Guid id,
        CategoryMoveRequest request,
        CancellationToken cancellationToken) =>
        Otgovor(await _kategorii.MoveAsync(id, request, cancellationToken));

    /// <summary>
    /// Нова подредба на децата на един родител, наведнъж. Влаченето в панела
    /// мести един възел, но запазва целия ред — иначе два бързи влачения
    /// оставят подредба, която зависи от това коя заявка е стигнала първа.
    /// </summary>
    [HttpPost("reorder")]
    [Authorize(Policy = Policies.Catalog)]
    public async Task<IActionResult> Reorder(
        CategoryReorderRequest request,
        CancellationToken cancellationToken) =>
        BezSadarzhanie(await _kategorii.ReorderAsync(request, cancellationToken));

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Policies.Catalog)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken) =>
        BezSadarzhanie(await _kategorii.DeleteAsync(id, cancellationToken));

    private IActionResult Otgovor<T>(Result<T> rezultat) => rezultat.Succeeded
        ? Ok(rezultat.Value)
        : Fail(Status(rezultat.Code), rezultat.Code, rezultat.Error);

    private IActionResult BezSadarzhanie(Result<bool> rezultat) => rezultat.Succeeded
        ? NoContent()
        : Fail(Status(rezultat.Code), rezultat.Code, rezultat.Error);

    private static int Status(string? code) => code switch
    {
        "category.not_found" => StatusCodes.Status404NotFound,

        // 409: заявката е разбираема и данните са наред, но противоречи на
        // състоянието на дървото. Панелът показва това като въпрос („премести
        // ли децата?“), не като грешка в поле.
        "category.has_children" => StatusCodes.Status409Conflict,
        "category.has_products" => StatusCodes.Status409Conflict,
        "category.cycle" => StatusCodes.Status409Conflict,
        "taxonomy.slug_taken" => StatusCodes.Status409Conflict,

        // „media.not_found“ нарочно остава 400: не липсва ресурсът на този
        // адрес, а стойност в тялото сочи към снимка, която я няма.
        _ => StatusCodes.Status400BadRequest,
    };
}
