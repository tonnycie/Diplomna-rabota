using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pero.Application.Catalog;
using Pero.Application.Common.Models;
using Pero.Domain.Common;

namespace Pero.Api.Controllers;

/// <summary>
/// Марките (Ф2.1). Четенето е под политика „служител“ — значи и редакторът, по
/// същата причина като при категориите: статия сочи към марка. Писането иска
/// „каталог“.
/// </summary>
[Route("api/brands")]
[Authorize(Policy = Policies.Staff)]
public class BrandsController : ApiControllerBase
{
    private readonly IBrandService _marki;

    public BrandsController(IBrandService marki)
    {
        _marki = marki;
    }

    [HttpGet]
    public async Task<IActionResult> Search(
        [FromQuery] BrandQuery query,
        CancellationToken cancellationToken) =>
        Ok(await _marki.SearchAsync(query, cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken) =>
        Otgovor(await _marki.GetAsync(id, cancellationToken));

    [HttpPost]
    [Authorize(Policy = Policies.Catalog)]
    public async Task<IActionResult> Create(
        BrandCreateRequest request,
        CancellationToken cancellationToken)
    {
        var rezultat = await _marki.CreateAsync(request, cancellationToken);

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
        BrandUpdateRequest request,
        CancellationToken cancellationToken) =>
        Otgovor(await _marki.UpdateAsync(id, request, cancellationToken));

    /// <summary>
    /// Масово действие върху избраните редове. Винаги 200 с отчет: частичният
    /// успех (някои редове пропуснати, с причина) е очакваният изход, не
    /// грешка на заявката.
    /// </summary>
    [HttpPost("bulk")]
    [Authorize(Policy = Policies.Catalog)]
    public async Task<IActionResult> Bulk(
        BrandBulkRequest request,
        CancellationToken cancellationToken) =>
        Ok(await _marki.BulkAsync(request, cancellationToken));

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Policies.Catalog)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var rezultat = await _marki.DeleteAsync(id, cancellationToken);

        return rezultat.Succeeded
            ? NoContent()
            : Fail(TaxonomyStatus.Of(rezultat.Code), rezultat.Code, rezultat.Error);
    }

    private IActionResult Otgovor<T>(Result<T> rezultat) => rezultat.Succeeded
        ? Ok(rezultat.Value)
        : Fail(TaxonomyStatus.Of(rezultat.Code), rezultat.Code, rezultat.Error);
}
