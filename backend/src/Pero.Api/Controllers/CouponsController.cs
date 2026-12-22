using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pero.Application.Common.Models;
using Pero.Application.Orders;
using Pero.Domain.Common;

namespace Pero.Api.Controllers;

/// <summary>
/// Купоните (Етап 12).
///
/// Политика `Orders`, не `Admin`: купонът е търговски инструмент и управителят
/// на магазина трябва да може да пусне кампания, без да чака администратора.
/// Методите на доставка остават под `Admin` (Етап 11), защото те важат за
/// всяка поръчка — купонът важи само за онзи, който знае кода.
/// </summary>
[Route("api/coupons")]
[Authorize(Policy = Policies.Orders)]
public class CouponsController : ApiControllerBase
{
    private readonly ICouponAdminService _kuponi;

    public CouponsController(ICouponAdminService kuponi)
    {
        _kuponi = kuponi;
    }

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        Ok(await _kuponi.ListAsync(cancellationToken));

    [HttpPost]
    public async Task<IActionResult> Create(
        CouponInput request,
        CancellationToken cancellationToken) =>
        Otgovor(
            await _kuponi.CreateAsync(request, cancellationToken),
            StatusCodes.Status201Created);

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(
        Guid id,
        CouponInput request,
        CancellationToken cancellationToken) =>
        Otgovor(await _kuponi.UpdateAsync(id, request, cancellationToken));

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var rezultat = await _kuponi.DeleteAsync(id, cancellationToken);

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
        "coupon.not_found" => Fail(StatusCodes.Status404NotFound, kod, greshka),

        // Зает код и ползван купон са КОНФЛИКТ: заявката е валидна,
        // състоянието на базата я отказва. Същото правило като при
        // таксономията от Етап 3 и методите от Етап 11.
        "coupon.code_taken" or "coupon.in_use" =>
            Fail(StatusCodes.Status409Conflict, kod, greshka),

        _ => Fail(StatusCodes.Status400BadRequest, kod, greshka),
    };
}
