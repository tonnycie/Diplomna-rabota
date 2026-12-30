using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pero.Application.Account;
using Pero.Application.Common.Interfaces;
using Pero.Application.Common.Models;

namespace Pero.Api.Controllers;

/// <summary>
/// Профилът и адресната книга на клиента (Етап 9).
///
/// `[Authorize]` БЕЗ политика — това е единствената зона в API-то, в която
/// влезлият без служебна роля е законен потребител. Всеки метод чете ид-то от
/// токена и работи само върху него: ид на потребител никога не идва от тялото
/// или от адреса, иначе една крайна точка „редактирай адрес“ редактира чужди
/// адреси.
///
/// Чуждият адрес връща **404**, не 403: 403 потвърждава, че такъв запис
/// съществува, а това е точно информацията, която чужд човек няма право да
/// получи.
/// </summary>
[Route("api/account")]
[Authorize]
public class AccountController : ApiControllerBase
{
    private readonly IAccountService _profil;
    private readonly ICurrentUser _currentUser;

    public AccountController(IAccountService profil, ICurrentUser currentUser)
    {
        _profil = profil;
        _currentUser = currentUser;
    }

    [HttpGet("profile")]
    public async Task<IActionResult> Profile(CancellationToken cancellationToken) =>
        await SKlientAsync(userId => _profil.ProfileAsync(userId, cancellationToken));

    [HttpPut("profile")]
    public async Task<IActionResult> UpdateProfile(
        UpdateProfileRequest request,
        CancellationToken cancellationToken) =>
        await SKlientAsync(userId =>
            _profil.UpdateProfileAsync(userId, request, cancellationToken));

    /// <summary>
    /// Смяна на потребителското име (решение 5). За всеки влязъл и само
    /// върху себе си — ид-то идва от токена, чужд профил няма как да се
    /// посочи. Името не пътува в claims, затова сесиите остават.
    /// </summary>
    [HttpPut("username")]
    public async Task<IActionResult> ChangeUsername(
        ChangeUsernameRequest request,
        CancellationToken cancellationToken) =>
        await SKlientAsync(userId =>
            _profil.ChangeUsernameAsync(userId, request, cancellationToken));

    /// <summary>
    /// Снимката на профила (решение 15). Политика „служител“: витрината още
    /// няма качване и клиентът няма достъп до медийната библиотека.
    /// </summary>
    [HttpPut("avatar")]
    [Authorize(Policy = Pero.Domain.Common.Policies.Staff)]
    public async Task<IActionResult> SetAvatar(
        ChangeAvatarRequest request,
        CancellationToken cancellationToken) =>
        await SKlientAsync(userId =>
            _profil.SetAvatarAsync(userId, request, cancellationToken));

    [HttpGet("addresses")]
    public async Task<IActionResult> Addresses(CancellationToken cancellationToken) =>
        await SKlientAsync(userId => _profil.AddressesAsync(userId, cancellationToken));

    [HttpPost("addresses")]
    public async Task<IActionResult> AddAddress(
        AddressInput request,
        CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return BezVhod();
        }

        var rezultat = await _profil.AddAddressAsync(userId, request, cancellationToken);

        if (!rezultat.Succeeded)
        {
            return Otkaz(rezultat.Code, rezultat.Error);
        }

        return Created($"/api/account/addresses/{rezultat.Value!.Id}", rezultat.Value);
    }

    [HttpPut("addresses/{id:guid}")]
    public async Task<IActionResult> UpdateAddress(
        Guid id,
        AddressInput request,
        CancellationToken cancellationToken) =>
        await SKlientAsync(userId =>
            _profil.UpdateAddressAsync(userId, id, request, cancellationToken));

    [HttpDelete("addresses/{id:guid}")]
    public async Task<IActionResult> DeleteAddress(Guid id, CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return BezVhod();
        }

        var rezultat = await _profil.DeleteAddressAsync(userId, id, cancellationToken);

        return rezultat.Succeeded
            ? NoContent()
            : Otkaz(rezultat.Code, rezultat.Error);
    }

    [HttpPost("addresses/{id:guid}/default")]
    public async Task<IActionResult> SetDefault(
        Guid id,
        SetDefaultAddressRequest request,
        CancellationToken cancellationToken) =>
        await SKlientAsync(userId =>
            _profil.SetDefaultAddressAsync(userId, id, request, cancellationToken));

    // Заглушката `GET orders` от Етап 9 (празен лист, докато поръчките ги
    // няма) беше махната в Етап 12: истинският списък е в `MyOrdersController`
    // на същия път. Обещанието се удържа — витрината вика същия адрес и нито
    // един ред от нея не се смени. Двата метода едновременно обаче даваха 500
    // (AmbiguousMatchException), а това не го виждаше никой, защото до Етап 12
    // нямаше тест, който да удари маршрута.

    // --- Помощници ---------------------------------------------------------

    /// <summary>
    /// Ид-то на влезлия, подадено на услугата. Един помощник за всички методи,
    /// за да няма начин някой от тях да пропусне проверката — или по-лошо, да
    /// вземе ид от адреса.
    /// </summary>
    private async Task<IActionResult> SKlientAsync<T>(Func<Guid, Task<Result<T>>> deystvie)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return BezVhod();
        }

        var rezultat = await deystvie(userId);

        return rezultat.Succeeded
            ? Ok(rezultat.Value)
            : Otkaz(rezultat.Code, rezultat.Error);
    }

    private IActionResult BezVhod() =>
        Fail(StatusCodes.Status401Unauthorized, "auth.no_user", "Няма влязъл потребител.");

    private IActionResult Otkaz(string? kod, string? greshka) => kod switch
    {
        "account.address_not_found" or "account.not_found" =>
            Fail(StatusCodes.Status404NotFound, kod, greshka),
        _ => Fail(StatusCodes.Status400BadRequest, kod, greshka),
    };
}
