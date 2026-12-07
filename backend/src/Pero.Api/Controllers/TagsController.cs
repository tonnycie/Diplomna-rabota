using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pero.Application.Catalog;
using Pero.Application.Common.Models;
using Pero.Domain.Common;

namespace Pero.Api.Controllers;

/// <summary>
/// Таговете (Ф2.1) — повод, получател, професия, свободен. Един контролер за
/// четирите вида (решение Р21): три таблици биха дали три еднакви контролера.
/// </summary>
[Route("api/tags")]
[Authorize(Policy = Policies.Media)]
public class TagsController : ApiControllerBase
{
    private readonly ITagService _tagove;

    public TagsController(ITagService tagove)
    {
        _tagove = tagove;
    }

    [HttpGet]
    public async Task<IActionResult> Search(
        [FromQuery] TagQuery query,
        CancellationToken cancellationToken) =>
        Ok(await _tagove.SearchAsync(query, cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken) =>
        Otgovor(await _tagove.GetAsync(id, cancellationToken));

    [HttpPost]
    [Authorize(Policy = Policies.Catalog)]
    public async Task<IActionResult> Create(
        TagCreateRequest request,
        CancellationToken cancellationToken)
    {
        var rezultat = await _tagove.CreateAsync(request, cancellationToken);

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
        TagUpdateRequest request,
        CancellationToken cancellationToken) =>
        Otgovor(await _tagove.UpdateAsync(id, request, cancellationToken));

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Policies.Catalog)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var rezultat = await _tagove.DeleteAsync(id, cancellationToken);

        return rezultat.Succeeded
            ? NoContent()
            : Fail(TaxonomyStatus.Of(rezultat.Code), rezultat.Code, rezultat.Error);
    }

    private IActionResult Otgovor<T>(Result<T> rezultat) => rezultat.Succeeded
        ? Ok(rezultat.Value)
        : Fail(TaxonomyStatus.Of(rezultat.Code), rezultat.Code, rezultat.Error);
}
