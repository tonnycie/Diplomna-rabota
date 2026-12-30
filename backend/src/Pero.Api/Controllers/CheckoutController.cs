using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pero.Application.Carts;
using Pero.Application.Checkout;
using Pero.Application.Common.Interfaces;
using Pero.Domain.Carts;

namespace Pero.Api.Controllers;

/// <summary>
/// Методите на доставка и плащане за текущата количка (Етап 11).
///
/// Анонимна, както количката: методите се показват и на гост. Самият checkout
/// екран и създаването на поръчка са Етап 12.
/// </summary>
[Route("api/checkout")]
[AllowAnonymous]
public class CheckoutController : ApiControllerBase
{
    private readonly ICheckoutOptionsService _opcii;
    private readonly ICurrentUser _currentUser;

    public CheckoutController(ICheckoutOptionsService opcii, ICurrentUser currentUser)
    {
        _opcii = opcii;
        _currentUser = currentUser;
    }

    [HttpGet("options")]
    public async Task<IActionResult> Options(CancellationToken cancellationToken)
    {
        var rezultat = await _opcii.OptionsAsync(Sobstvenik(), cancellationToken);

        return rezultat.Succeeded
            ? Ok(rezultat.Value)
            : Fail(StatusCodes.Status400BadRequest, rezultat.Code, rezultat.Error);
    }

    /// <summary>
    /// Офисите по град (Р116). Търсене, не падащ списък: падащ списък с 400
    /// офиса е списък, в който никой не намира своя. С `method` — само
    /// офисите, които избраният метод приема (Р240).
    /// </summary>
    [HttpGet("offices")]
    public async Task<IActionResult> Offices(
        [FromQuery] string? city,
        [FromQuery] string? carrier,
        [FromQuery] bool? automats,
        [FromQuery] string? method,
        CancellationToken cancellationToken)
    {
        var rezultat = await _opcii.OfficesAsync(
            new OfficeQuery(city ?? string.Empty, carrier, automats, method),
            cancellationToken);

        return Ok(rezultat.Value);
    }

    private CartOwner Sobstvenik()
    {
        if (_currentUser.UserId is { } potrebitel)
        {
            return CartOwner.Klient(potrebitel);
        }

        var surov = Request.Cookies[CartLimits.ImeNaBiskvitka];

        return CartOwner.Gost(Guid.TryParse(surov, out var klyuch) ? klyuch : null);
    }
}
