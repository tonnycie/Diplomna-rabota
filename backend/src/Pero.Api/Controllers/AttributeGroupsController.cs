using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pero.Application.Catalog;
using Pero.Application.Common.Models;
using Pero.Domain.Common;

namespace Pero.Api.Controllers;

/// <summary>
/// Групите за спецификациите. Малък контролер за малък речник: групите са
/// единици и нямат нужда от страници и търсене.
/// </summary>
[Route("api/attribute-groups")]
[Authorize(Policy = Policies.Media)]
public class AttributeGroupsController : ApiControllerBase
{
    private readonly IAttributeGroupService _grupi;

    public AttributeGroupsController(IAttributeGroupService grupi)
    {
        _grupi = grupi;
    }

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        Ok(await _grupi.ListAsync(cancellationToken));

    [HttpPost]
    [Authorize(Policy = Policies.Catalog)]
    public async Task<IActionResult> Create(
        AttributeGroupCreateRequest request,
        CancellationToken cancellationToken)
    {
        var rezultat = await _grupi.CreateAsync(request, cancellationToken);

        if (!rezultat.Succeeded)
        {
            return Fail(TaxonomyStatus.Of(rezultat.Code), rezultat.Code, rezultat.Error);
        }

        // 201, както всяко друго създаване в проекта. Без заглавка „Location“:
        // групите се четат като списък и нямат адрес по едно ид, а маршрут,
        // който никой не вика, е по-лошо от липсваща незадължителна заглавка.
        return StatusCode(StatusCodes.Status201Created, rezultat.Value);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = Policies.Catalog)]
    public async Task<IActionResult> Update(
        Guid id,
        AttributeGroupUpdateRequest request,
        CancellationToken cancellationToken) =>
        Otgovor(await _grupi.UpdateAsync(id, request, cancellationToken));

    [HttpPost("reorder")]
    [Authorize(Policy = Policies.Catalog)]
    public async Task<IActionResult> Reorder(
        AttributeGroupReorderRequest request,
        CancellationToken cancellationToken)
    {
        var rezultat = await _grupi.ReorderAsync(request, cancellationToken);

        return rezultat.Succeeded
            ? NoContent()
            : Fail(TaxonomyStatus.Of(rezultat.Code), rezultat.Code, rezultat.Error);
    }

    /// <summary>
    /// Изтриването оставя атрибутите без група и връща колко са — панелът го
    /// казва предварително, за да не изненада.
    /// </summary>
    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Policies.Catalog)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken) =>
        Otgovor(await _grupi.DeleteAsync(id, cancellationToken));

    private IActionResult Otgovor<T>(Result<T> rezultat) => rezultat.Succeeded
        ? Ok(rezultat.Value)
        : Fail(TaxonomyStatus.Of(rezultat.Code), rezultat.Code, rezultat.Error);
}
