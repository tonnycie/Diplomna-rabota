using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pero.Application.Catalog;
using Pero.Application.Common.Models;
using Pero.Domain.Common;

namespace Pero.Api.Controllers;

/// <summary>
/// Списъците на продукта: галерия, спецификации, съвместимост (Етап 5.5) и свързани
/// продукти (Р212).
///
/// Всеки се чете и записва НАВЕДНЪЖ, с `PUT`. Редакторът влачи миниатюри,
/// попълва таблица със свойства и закача продукти, после натиска запис —
/// крайни точки за един ред биха значели подредба, която зависи от това коя
/// заявка е стигнала първа.
/// </summary>
[Authorize(Policy = Policies.Staff)]
public class ProductContentController : ApiControllerBase
{
    private readonly IProductContentService _sadarzhanie;

    public ProductContentController(IProductContentService sadarzhanie)
    {
        _sadarzhanie = sadarzhanie;
    }

    [HttpGet("api/products/{productId:guid}/images")]
    public async Task<IActionResult> Images(Guid productId, CancellationToken cancellationToken) =>
        Otgovor(await _sadarzhanie.ImagesAsync(productId, cancellationToken));

    [HttpPut("api/products/{productId:guid}/images")]
    [Authorize(Policy = Policies.Catalog)]
    public async Task<IActionResult> SetImages(
        Guid productId,
        ProductImagesRequest request,
        CancellationToken cancellationToken) =>
        Otgovor(await _sadarzhanie.SetImagesAsync(productId, request, cancellationToken));

    [HttpGet("api/products/{productId:guid}/specs")]
    public async Task<IActionResult> Specs(Guid productId, CancellationToken cancellationToken) =>
        Otgovor(await _sadarzhanie.SpecsAsync(productId, cancellationToken));

    [HttpPut("api/products/{productId:guid}/specs")]
    [Authorize(Policy = Policies.Catalog)]
    public async Task<IActionResult> SetSpecs(
        Guid productId,
        ProductSpecsRequest request,
        CancellationToken cancellationToken) =>
        Otgovor(await _sadarzhanie.SetSpecsAsync(productId, request, cancellationToken));

    [HttpGet("api/products/{productId:guid}/compatibility")]
    public async Task<IActionResult> Compatibility(
        Guid productId,
        CancellationToken cancellationToken) =>
        Otgovor(await _sadarzhanie.CompatibilityAsync(productId, cancellationToken));

    [HttpPut("api/products/{productId:guid}/compatibility")]
    [Authorize(Policy = Policies.Catalog)]
    public async Task<IActionResult> SetCompatibility(
        Guid productId,
        ProductCompatibilityRequest request,
        CancellationToken cancellationToken) =>
        Otgovor(await _sadarzhanie.SetCompatibilityAsync(productId, request, cancellationToken));

    [HttpGet("api/products/{productId:guid}/links")]
    public async Task<IActionResult> Links(Guid productId, CancellationToken cancellationToken) =>
        Otgovor(await _sadarzhanie.LinksAsync(productId, cancellationToken));

    [HttpPut("api/products/{productId:guid}/links")]
    [Authorize(Policy = Policies.Catalog)]
    public async Task<IActionResult> SetLinks(
        Guid productId,
        ProductLinksRequest request,
        CancellationToken cancellationToken) =>
        Otgovor(await _sadarzhanie.SetLinksAsync(productId, request, cancellationToken));

    private IActionResult Otgovor<T>(Result<T> rezultat) => rezultat.Succeeded
        ? Ok(rezultat.Value)
        : Fail(TaxonomyStatus.Of(rezultat.Code), rezultat.Code, rezultat.Error);
}
