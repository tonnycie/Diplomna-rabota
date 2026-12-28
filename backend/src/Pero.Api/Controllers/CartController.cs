using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pero.Application.Carts;
using Pero.Application.Common.Interfaces;
using Pero.Application.Common.Models;
using Pero.Domain.Carts;

namespace Pero.Api.Controllers;

/// <summary>
/// Количката (Етап 10).
///
/// Единственият контролер БЕЗ `[Authorize]`, който пише в базата: количката
/// работи за гост, защото изискване за профил преди количката изхвърля точно
/// купувача, който още не е решил (около един на четири изоставя заради
/// искане да си направи профил — Baymard).
///
/// Самоличността идва оттук, не от услугата: токенът, ако го има, иначе
/// бисквитката `pero_cart`. Услугата получава <see cref="CartOwner"/> и не
/// знае нищо за HTTP.
/// </summary>
[Route("api/cart")]
[AllowAnonymous]
public class CartController : ApiControllerBase
{
    private readonly ICartService _kolichki;
    private readonly ICurrentUser _currentUser;
    private readonly IDateTime _clock;

    public CartController(ICartService kolichki, ICurrentUser currentUser, IDateTime clock)
    {
        _kolichki = kolichki;
        _currentUser = currentUser;
        _clock = clock;
    }

    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken cancellationToken) =>
        // Четенето НЕ слага бисквитка: иначе всеки робот, минал през
        // `/kolichka`, получава ключ и оставя следа. Ключът се ражда при
        // първото добавяне.
        Otgovor(await _kolichki.GetAsync(Sobstvenik(), cancellationToken), slagaBiskvitka: false);

    /// <summary>
    /// „Допълни поръчката“ (Р213). И това е четене: не слага бисквитка, а без
    /// количка връща празен списък.
    /// </summary>
    [HttpGet("suggestions")]
    public async Task<IActionResult> Suggestions(CancellationToken cancellationToken) =>
        Ok(await _kolichki.SuggestionsAsync(Sobstvenik(), cancellationToken));

    [HttpPost("items")]
    public async Task<IActionResult> Add(
        AddToCartRequest request,
        CancellationToken cancellationToken)
    {
        var sobstvenik = Sobstvenik();

        // Ключът се ражда ТУК, преди услугата, за да може същият да отиде и в
        // базата, и в бисквитката. Роден вътре в услугата, той би искал да се
        // върне обратно през изгледа — тоест поле в отговора, което витрината
        // няма за какво да ползва.
        if (sobstvenik.UserId is null && sobstvenik.GuestCartId is null)
        {
            sobstvenik = CartOwner.Gost(Guid.CreateVersion7());
        }

        var rezultat = await _kolichki.AddAsync(sobstvenik, request, cancellationToken);

        return Otgovor(
            rezultat,
            slagaBiskvitka: rezultat.Succeeded && sobstvenik.UserId is null,
            klyuch: sobstvenik.GuestCartId);
    }

    [HttpPut("items/{id:guid}")]
    public async Task<IActionResult> Update(
        Guid id,
        UpdateCartItemRequest request,
        CancellationToken cancellationToken) =>
        Otgovor(
            await _kolichki.UpdateQuantityAsync(Sobstvenik(), id, request, cancellationToken),
            slagaBiskvitka: false);

    [HttpDelete("items/{id:guid}")]
    public async Task<IActionResult> Remove(Guid id, CancellationToken cancellationToken) =>
        Otgovor(
            await _kolichki.RemoveAsync(Sobstvenik(), id, cancellationToken),
            slagaBiskvitka: false);

    [HttpDelete]
    public async Task<IActionResult> Clear(CancellationToken cancellationToken) =>
        Otgovor(await _kolichki.ClearAsync(Sobstvenik(), cancellationToken), slagaBiskvitka: false);

    // --- Помощници ---------------------------------------------------------

    /// <summary>
    /// Чия е количката. Влезлият има предимство: бисквитката може още да носи
    /// стар ключ от преди входа, а профилната количка е онази, която той
    /// очаква да види.
    /// </summary>
    private CartOwner Sobstvenik()
    {
        if (_currentUser.UserId is { } potrebitel)
        {
            return CartOwner.Klient(potrebitel);
        }

        var surov = Request.Cookies[CartLimits.ImeNaBiskvitka];

        return CartOwner.Gost(Guid.TryParse(surov, out var klyuch) ? klyuch : null);
    }

    private IActionResult Otgovor(
        Result<CartView> rezultat,
        bool slagaBiskvitka,
        Guid? klyuch = null)
    {
        if (slagaBiskvitka && klyuch is { } stoynost)
        {
            Response.Cookies.Append(
                CartLimits.ImeNaBiskvitka,
                stoynost.ToString(),
                new CookieOptions
                {
                    // HttpOnly, защото витрината никога не чете ключа: тя пита
                    // `/api/cart`, а бисквитката пътува сама. Достъпна от
                    // JavaScript, тя би станала още едно място, от което
                    // чужда количка може да се вземе с вмъкнат скрипт.
                    HttpOnly = true,
                    Secure = Request.IsHttps,

                    // `Lax`, не `Strict`: при `Strict` количката изчезва, щом
                    // човекът дойде по връзка отвън — тоест точно при
                    // връщането от писмо за изоставена количка (Етап 19).
                    SameSite = SameSiteMode.Lax,
                    Expires = _clock.Now.AddDays(CartLimits.DniZhivotNaGost),
                    Path = "/",
                });
        }

        return rezultat.Succeeded
            ? Ok(rezultat.Value)
            : Otkaz(rezultat.Code, rezultat.Error);
    }

    private IActionResult Otkaz(string? kod, string? greshka) => kod switch
    {
        "cart.item_not_found" or "cart.variant_not_found" =>
            Fail(StatusCodes.Status404NotFound, kod, greshka),
        _ => Fail(StatusCodes.Status400BadRequest, kod, greshka),
    };
}
