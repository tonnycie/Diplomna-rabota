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

    /// <summary>Кадрите за 360° изглед: редът в отговора е редът на въртене.</summary>
    [HttpGet("api/products/{productId:guid}/spin-images")]
    public async Task<IActionResult> SpinImages(
        Guid productId,
        CancellationToken cancellationToken) =>
        Otgovor(await _sadarzhanie.SpinImagesAsync(productId, cancellationToken));

    [HttpPut("api/products/{productId:guid}/spin-images")]
    [Authorize(Policy = Policies.Catalog)]
    public async Task<IActionResult> SetSpinImages(
        Guid productId,
        ProductSpinImagesRequest request,
        CancellationToken cancellationToken) =>
        Otgovor(await _sadarzhanie.SetSpinImagesAsync(productId, request, cancellationToken));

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

    [HttpGet("api/products/{productId:guid}/bundles")]
    public async Task<IActionResult> Bundles(Guid productId, CancellationToken cancellationToken) =>
        Otgovor(await _sadarzhanie.BundlesAsync(productId, cancellationToken));

    [HttpPut("api/products/{productId:guid}/bundles")]
    [Authorize(Policy = Policies.Catalog)]
    public async Task<IActionResult> SetBundles(
        Guid productId,
        ProductBundlesRequest request,
        CancellationToken cancellationToken)
    {
        var rezultat = await _sadarzhanie.SetBundlesAsync(productId, request, cancellationToken);

        // „bundle.not_found“ ТУК е 400, не 404-то от `TaxonomyStatus`:
        // ресурсът на адреса (продуктът) си е на мястото, а стойност в
        // тялото сочи към бъндъл, който го няма — както „media.not_found“
        // при галерията.
        return !rezultat.Succeeded && rezultat.Code == "bundle.not_found"
            ? Fail(StatusCodes.Status400BadRequest, rezultat.Code, rezultat.Error)
            : Otgovor(rezultat);
    }

    [HttpGet("api/products/{productId:guid}/variations")]
    public async Task<IActionResult> Variations(
        Guid productId,
        CancellationToken cancellationToken) =>
        Otgovor(await _sadarzhanie.VariationsAsync(productId, cancellationToken));

    [HttpPut("api/products/{productId:guid}/variations")]
    [Authorize(Policy = Policies.Catalog)]
    public async Task<IActionResult> SetVariations(
        Guid productId,
        ProductVariationsRequest request,
        CancellationToken cancellationToken) =>
        Otgovor(await _sadarzhanie.SetVariationsAsync(productId, request, cancellationToken));

    private IActionResult Otgovor<T>(Result<T> rezultat) => rezultat.Succeeded
        ? Ok(rezultat.Value)
        : Fail(TaxonomyStatus.Of(rezultat.Code), rezultat.Code, rezultat.Error);
}
