using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pero.Application.Catalog;
using Pero.Application.Common.Models;
using Pero.Domain.Common;

namespace Pero.Api.Controllers;

/// <summary>
/// Категорийното дърво (Ф2.1).
///
/// Четенето е под политика „служител“, тоест и редакторът: блог статия сочи към
/// категория, значи редакторът трябва да види дървото, за да избере. Писането
/// иска „каталог“ — атрибутът на метода се НАТРУПВА върху този на класа и
/// двата са „И“, което тук е точно каквото трябва, защото „каталог“ е
/// подмножество на „служител“.
/// </summary>
[Route("api/categories")]
[Authorize(Policy = Policies.Staff)]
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

    /// <summary>
    /// Табличният изглед на страница „Категории“. Литерален сегмент преди
    /// `{id:guid}` — няма как да се сбърка с ид, защото ид-то е с
    /// ограничение guid.
    /// </summary>
    [HttpGet("table")]
    public async Task<IActionResult> Table(
        [FromQuery] CategoryTableQuery query,
        CancellationToken cancellationToken) =>
        Ok(await _kategorii.GetTableAsync(query, cancellationToken));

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
            return Fail(TaxonomyStatus.Of(rezultat.Code), rezultat.Code, rezultat.Error);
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

    /// <summary>
    /// Масово действие върху избраните редове. Винаги 200 с отчет: частичният
    /// успех (някои редове пропуснати, с причина) е очакваният изход, не
    /// грешка на заявката.
    /// </summary>
    [HttpPost("bulk")]
    [Authorize(Policy = Policies.Catalog)]
    public async Task<IActionResult> Bulk(
        CategoryBulkRequest request,
        CancellationToken cancellationToken) =>
        Ok(await _kategorii.BulkAsync(request, cancellationToken));

    /// <summary>
    /// Филтрите на категорията, подредени. Отговорът казва и чии са, когато
    /// категорията ги наследява от предшественик.
    /// </summary>
    [HttpGet("{id:guid}/attributes")]
    public async Task<IActionResult> GetAttributes(
        Guid id,
        CancellationToken cancellationToken) =>
        Otgovor(await _kategorii.GetAttributesAsync(id, cancellationToken));

    /// <summary>
    /// Цялата връзка наведнъж — редът в списъка е редът на филтрите. Отделна
    /// точка от PUT на категорията, а не поле в него: филтрите се подреждат с
    /// влачене и се пращат десетина пъти, докато името и SEO полетата се
    /// пишат веднъж, и двете неща не бива да минават през една заявка.
    /// </summary>
    [HttpPut("{id:guid}/attributes")]
    [Authorize(Policy = Policies.Catalog)]
    public async Task<IActionResult> SetAttributes(
        Guid id,
        CategoryAttributesRequest request,
        CancellationToken cancellationToken) =>
        Otgovor(await _kategorii.SetAttributesAsync(id, request, cancellationToken));

    private IActionResult Otgovor<T>(Result<T> rezultat) => rezultat.Succeeded
        ? Ok(rezultat.Value)
        : Fail(TaxonomyStatus.Of(rezultat.Code), rezultat.Code, rezultat.Error);

    private IActionResult BezSadarzhanie(Result<bool> rezultat) => rezultat.Succeeded
        ? NoContent()
        : Fail(TaxonomyStatus.Of(rezultat.Code), rezultat.Code, rezultat.Error);
}
