using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pero.Application.Checkout;
using Pero.Application.Common.Models;
using Pero.Domain.Common;

namespace Pero.Api.Controllers;

/// <summary>
/// Методите на доставка и плащане (Етап 11).
///
/// Политика `Admin`, не `Catalog`: цената на доставката важи за всяка поръчка
/// и една грешка в нея пипа целия магазин наведнъж. Управителят пипа цени на
/// продукти; методите са настройка на магазина.
/// </summary>
[Route("api")]
[Authorize(Policy = Policies.Admin)]
public class ShippingController : ApiControllerBase
{
    private readonly IShippingAdminService _metodi;

    public ShippingController(IShippingAdminService metodi)
    {
        _metodi = metodi;
    }

    [HttpGet("shipping/methods")]
    public async Task<IActionResult> Shipping(CancellationToken cancellationToken) =>
        Ok(await _metodi.ShippingAsync(cancellationToken));

    [HttpPost("shipping/methods")]
    public async Task<IActionResult> CreateShipping(
        ShippingMethodInput request,
        CancellationToken cancellationToken) =>
        Otgovor(await _metodi.CreateShippingAsync(request, cancellationToken), StatusCodes.Status201Created);

    [HttpPut("shipping/methods/{id:guid}")]
    public async Task<IActionResult> UpdateShipping(
        Guid id,
        ShippingMethodInput request,
        CancellationToken cancellationToken) =>
        Otgovor(await _metodi.UpdateShippingAsync(id, request, cancellationToken));

    [HttpDelete("shipping/methods/{id:guid}")]
    public async Task<IActionResult> DeleteShipping(Guid id, CancellationToken cancellationToken)
    {
        var rezultat = await _metodi.DeleteShippingAsync(id, cancellationToken);

        return rezultat.Succeeded ? NoContent() : Otkaz(rezultat.Code, rezultat.Error);
    }

    [HttpGet("payment/methods")]
    public async Task<IActionResult> Payment(CancellationToken cancellationToken) =>
        Ok(await _metodi.PaymentAsync(cancellationToken));

    [HttpPost("payment/methods")]
    public async Task<IActionResult> CreatePayment(
        PaymentMethodInput request,
        CancellationToken cancellationToken) =>
        Otgovor(await _metodi.CreatePaymentAsync(request, cancellationToken), StatusCodes.Status201Created);

    [HttpPut("payment/methods/{id:guid}")]
    public async Task<IActionResult> UpdatePayment(
        Guid id,
        PaymentMethodInput request,
        CancellationToken cancellationToken) =>
        Otgovor(await _metodi.UpdatePaymentAsync(id, request, cancellationToken));

    [HttpDelete("payment/methods/{id:guid}")]
    public async Task<IActionResult> DeletePayment(Guid id, CancellationToken cancellationToken)
    {
        var rezultat = await _metodi.DeletePaymentAsync(id, cancellationToken);

        return rezultat.Succeeded ? NoContent() : Otkaz(rezultat.Code, rezultat.Error);
    }

    private IActionResult Otgovor<T>(Result<T> rezultat, int uspeh = StatusCodes.Status200OK)
    {
        if (!rezultat.Succeeded)
        {
            return Otkaz(rezultat.Code, rezultat.Error);
        }

        return uspeh == StatusCodes.Status201Created
            ? StatusCode(StatusCodes.Status201Created, rezultat.Value)
            : Ok(rezultat.Value);
    }

    private IActionResult Otkaz(string? kod, string? greshka) => kod switch
    {
        "shipping.not_found" or "payment.not_found" =>
            Fail(StatusCodes.Status404NotFound, kod, greshka),

        // „Зает код“, „ползва се“ и „заключен код“ са КОНФЛИКТ, не лоша
        // заявка: заявката е валидна, състоянието на базата я отказва. Същото
        // правило като при таксономията от Етап 3.
        "shipping.code_taken" or "payment.code_taken"
            or "shipping.method_in_use" or "payment.method_in_use"
            or "shipping.code_locked" or "payment.code_locked" =>
            Fail(StatusCodes.Status409Conflict, kod, greshka),

        _ => Fail(StatusCodes.Status400BadRequest, kod, greshka),
    };
}
