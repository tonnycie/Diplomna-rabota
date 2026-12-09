using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pero.Application.Catalog;
using Pero.Application.Common.Models;
using Pero.Domain.Common;

namespace Pero.Api.Controllers;

/// <summary>
/// Вариантите — онова, което клиентът слага в количката (Ф2.1, Ф2.2).
///
/// Вариантите висят под продукта при списък, създаване, матрица и подредба, а
/// се променят и трият по свой адрес: същото разпределение като при сериите на
/// марка и стойностите на атрибут. Вариант без продукт не съществува, но
/// панелът не бива да помни чий е даден вариант, за да му смени цената.
/// </summary>
[Authorize(Policy = Policies.Staff)]
public class VariantsController : ApiControllerBase
{
    private readonly IProductVariantService _varianti;

    public VariantsController(IProductVariantService varianti)
    {
        _varianti = varianti;
    }

    [HttpGet("api/products/{productId:guid}/variants")]
    public async Task<IActionResult> List(Guid productId, CancellationToken cancellationToken) =>
        Otgovor(await _varianti.ListAsync(productId, cancellationToken));

    [HttpPost("api/products/{productId:guid}/variants")]
    [Authorize(Policy = Policies.Catalog)]
    public async Task<IActionResult> Create(
        Guid productId,
        VariantCreateRequest request,
        CancellationToken cancellationToken)
    {
        var rezultat = await _varianti.CreateAsync(productId, request, cancellationToken);

        if (!rezultat.Succeeded)
        {
            return Fail(TaxonomyStatus.Of(rezultat.Code), rezultat.Code, rezultat.Error);
        }

        return Created($"/api/variants/{rezultat.Value!.Id}", rezultat.Value);
    }

    /// <summary>
    /// Матрицата: декартовото произведение на избраните оси. Отговорът казва
    /// колко са създадени, колко е прескочила и дали е махнала „празния“
    /// вариант — инак редакторът вижда девет реда вместо дванайсет и не знае
    /// защо.
    /// </summary>
    [HttpPost("api/products/{productId:guid}/variants/generate")]
    [Authorize(Policy = Policies.Catalog)]
    public async Task<IActionResult> Generate(
        Guid productId,
        VariantGenerateRequest request,
        CancellationToken cancellationToken) =>
        Otgovor(await _varianti.GenerateAsync(productId, request, cancellationToken));

    [HttpPost("api/products/{productId:guid}/variants/reorder")]
    [Authorize(Policy = Policies.Catalog)]
    public async Task<IActionResult> Reorder(
        Guid productId,
        VariantReorderRequest request,
        CancellationToken cancellationToken) =>
        BezSadarzhanie(await _varianti.ReorderAsync(productId, request, cancellationToken));

    [HttpPut("api/variants/{id:guid}")]
    [Authorize(Policy = Policies.Catalog)]
    public async Task<IActionResult> Update(
        Guid id,
        VariantUpdateRequest request,
        CancellationToken cancellationToken) =>
        Otgovor(await _varianti.UpdateAsync(id, request, cancellationToken));

    [HttpDelete("api/variants/{id:guid}")]
    [Authorize(Policy = Policies.Catalog)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken) =>
        BezSadarzhanie(await _varianti.DeleteAsync(id, cancellationToken));

    /// <summary>
    /// Историята на цените. Чете се от екрана на варианта; правилото „най-
    /// ниската от последните 30 дни“ се прилага в Етап 8, където се показва
    /// зачертаната цена.
    /// </summary>
    [HttpGet("api/variants/{id:guid}/price-history")]
    public async Task<IActionResult> PriceHistory(Guid id, CancellationToken cancellationToken) =>
        Otgovor(await _varianti.PriceHistoryAsync(id, cancellationToken));

    private IActionResult Otgovor<T>(Result<T> rezultat) => rezultat.Succeeded
        ? Ok(rezultat.Value)
        : Fail(TaxonomyStatus.Of(rezultat.Code), rezultat.Code, rezultat.Error);

    private IActionResult BezSadarzhanie(Result<bool> rezultat) => rezultat.Succeeded
        ? NoContent()
        : Fail(TaxonomyStatus.Of(rezultat.Code), rezultat.Code, rezultat.Error);
}
