using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pero.Application.Checkout;
using Pero.Domain.Common;

namespace Pero.Api.Controllers;

/// <summary>
/// Класовете за доставка (Р318).
///
/// Четенето е с политика `Staff`: менюто в продукта го чете и редакторът.
/// Писането е `Admin`, както методите на доставка — надбавката пипа цената на
/// всяка поръчка с продукт от класа. Без логика: кодовете са от услугата.
/// </summary>
[Route("api/shipping/classes")]
[Authorize(Policy = Policies.Staff)]
public class ShippingClassesController : ApiControllerBase
{
    private readonly IShippingClassService _klasove;

    public ShippingClassesController(IShippingClassService klasove)
    {
        _klasove = klasove;
    }

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        Ok(await _klasove.ListAsync(cancellationToken));

    [HttpPost]
    [Authorize(Policy = Policies.Admin)]
    public async Task<IActionResult> Create(ShippingClassInput request, CancellationToken cancellationToken)
    {
        var rezultat = await _klasove.CreateAsync(request, cancellationToken);

        return rezultat.Succeeded
            ? StatusCode(StatusCodes.Status201Created, rezultat.Value)
            : Otkaz(rezultat.Code, rezultat.Error);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = Policies.Admin)]
    public async Task<IActionResult> Update(Guid id, ShippingClassInput request, CancellationToken cancellationToken)
    {
        var rezultat = await _klasove.UpdateAsync(id, request, cancellationToken);

        return rezultat.Succeeded ? Ok(rezultat.Value) : Otkaz(rezultat.Code, rezultat.Error);
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Policies.Admin)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var rezultat = await _klasove.DeleteAsync(id, cancellationToken);

        return rezultat.Succeeded ? NoContent() : Otkaz(rezultat.Code, rezultat.Error);
    }

    /// <summary>„Зает“ и „ползва се“ са конфликт, не лоша заявка — както при методите.</summary>
    private IActionResult Otkaz(string? kod, string? greshka) => kod switch
    {
        "shipping_class.not_found" => Fail(StatusCodes.Status404NotFound, kod, greshka),
        "shipping_class.name_taken" or "shipping_class.in_use" => Fail(StatusCodes.Status409Conflict, kod, greshka),
        _ => Fail(StatusCodes.Status400BadRequest, kod, greshka),
    };
}
