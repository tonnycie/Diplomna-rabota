using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pero.Application.Catalog;
using Pero.Application.Common.Models;
using Pero.Domain.Common;

namespace Pero.Api.Controllers;

/// <summary>
/// Мениджърът на бъндълите „Често купувани заедно“ (Р218, Р219).
///
/// Четенето е под `Staff`, писането под `Catalog` — като другите екрани на
/// каталога: редакторът вижда списъка, но съставът на предложенията е
/// търговско решение.
///
/// Закачанията към продукт не са тук, а в `ProductContentController`, при
/// другите списъци на продукта (Р220).
/// </summary>
[Route("api/bundles")]
[Authorize(Policy = Policies.Staff)]
public class BundlesController : ApiControllerBase
{
    private readonly IBundleService _bandali;

    public BundlesController(IBundleService bandali)
    {
        _bandali = bandali;
    }

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] BundleQuery query,
        CancellationToken cancellationToken) =>
        Ok(await _bandali.ListAsync(query, cancellationToken));

    // Стои ПРЕД `{id}` в маршрутите: иначе „all“ се чете като ид. Тук идът е
    // с `:guid` и сблъсък няма, но редът го казва и на следващия четящ.
    [HttpGet("all")]
    public async Task<IActionResult> All(CancellationToken cancellationToken) =>
        Ok(await _bandali.AllAsync(cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken) =>
        Otgovor(await _bandali.GetAsync(id, cancellationToken));

    [HttpPost]
    [Authorize(Policy = Policies.Catalog)]
    public async Task<IActionResult> Create(
        BundleInput request,
        CancellationToken cancellationToken)
    {
        var rezultat = await _bandali.CreateAsync(request, cancellationToken);

        return rezultat.Succeeded
            ? StatusCode(StatusCodes.Status201Created, rezultat.Value)
            : Otgovor(rezultat);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = Policies.Catalog)]
    public async Task<IActionResult> Update(
        Guid id,
        BundleInput request,
        CancellationToken cancellationToken) =>
        Otgovor(await _bandali.UpdateAsync(id, request, cancellationToken));

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Policies.Catalog)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var rezultat = await _bandali.DeleteAsync(id, cancellationToken);

        return rezultat.Succeeded
            ? NoContent()
            : Fail(TaxonomyStatus.Of(rezultat.Code), rezultat.Code, rezultat.Error);
    }

    private IActionResult Otgovor<T>(Result<T> rezultat) => rezultat.Succeeded
        ? Ok(rezultat.Value)
        : Fail(TaxonomyStatus.Of(rezultat.Code), rezultat.Code, rezultat.Error);
}
