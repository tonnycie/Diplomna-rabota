using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pero.Application.Catalog;
using Pero.Application.Common.Models;
using Pero.Domain.Common;

namespace Pero.Api.Controllers;

/// <summary>
/// Сериите. Два адреса нарочно: списъкът и създаването висят под марката,
/// защото серия без марка няма смисъл, а четенето и промяната на една серия
/// са под собствения ѝ адрес, за да не трябва панелът да помни чия е.
///
/// Затова и класът е без общ `[Route]` — всеки метод носи целия си път.
/// </summary>
[Authorize(Policy = Policies.Media)]
public class SeriesController : ApiControllerBase
{
    private readonly ISeriesService _serii;

    public SeriesController(ISeriesService serii)
    {
        _serii = serii;
    }

    [HttpGet("api/brands/{brandId:guid}/series")]
    public async Task<IActionResult> List(Guid brandId, CancellationToken cancellationToken) =>
        Otgovor(await _serii.ListAsync(brandId, cancellationToken));

    [HttpGet("api/series/{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken) =>
        Otgovor(await _serii.GetAsync(id, cancellationToken));

    [HttpPost("api/brands/{brandId:guid}/series")]
    [Authorize(Policy = Policies.Catalog)]
    public async Task<IActionResult> Create(
        Guid brandId,
        SeriesCreateRequest request,
        CancellationToken cancellationToken)
    {
        var rezultat = await _serii.CreateAsync(brandId, request, cancellationToken);

        if (!rezultat.Succeeded)
        {
            return Fail(TaxonomyStatus.Of(rezultat.Code), rezultat.Code, rezultat.Error);
        }

        return CreatedAtAction(nameof(Get), new { id = rezultat.Value!.Id }, rezultat.Value);
    }

    [HttpPut("api/series/{id:guid}")]
    [Authorize(Policy = Policies.Catalog)]
    public async Task<IActionResult> Update(
        Guid id,
        SeriesUpdateRequest request,
        CancellationToken cancellationToken) =>
        Otgovor(await _serii.UpdateAsync(id, request, cancellationToken));

    [HttpDelete("api/series/{id:guid}")]
    [Authorize(Policy = Policies.Catalog)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var rezultat = await _serii.DeleteAsync(id, cancellationToken);

        return rezultat.Succeeded
            ? NoContent()
            : Fail(TaxonomyStatus.Of(rezultat.Code), rezultat.Code, rezultat.Error);
    }

    private IActionResult Otgovor<T>(Result<T> rezultat) => rezultat.Succeeded
        ? Ok(rezultat.Value)
        : Fail(TaxonomyStatus.Of(rezultat.Code), rezultat.Code, rezultat.Error);
}
