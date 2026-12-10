using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pero.Application.Seo;
using Pero.Domain.Common;

namespace Pero.Api.Controllers;

/// <summary>
/// Пренасочванията (решение Р55, Етап 6.5).
///
/// Четенето е за целия екип: „къде отива този стар адрес“ е въпрос, който
/// задава и човекът от поддръжката. Промяната е за онези, които управляват
/// адресите — политиката на класа е по-ниската, по-високата стои на
/// добавянето и изтриването, защото ASP.NET изисква И двете.
/// </summary>
[Route("api/redirects")]
[Authorize(Policy = Policies.Staff)]
public class RedirectsController : ApiControllerBase
{
    private readonly IRedirectService _prenasochvaniya;

    public RedirectsController(IRedirectService prenasochvaniya)
    {
        _prenasochvaniya = prenasochvaniya;
    }

    [HttpGet]
    public async Task<IActionResult> Get(
        [FromQuery] RedirectQuery query,
        CancellationToken cancellationToken) =>
        Ok(await _prenasochvaniya.GetAsync(query, cancellationToken));

    [HttpPost]
    [Authorize(Policy = Policies.Catalog)]
    public async Task<IActionResult> Create(
        RedirectCreateRequest request,
        CancellationToken cancellationToken)
    {
        var rezultat = await _prenasochvaniya.CreateAsync(request, cancellationToken);

        if (rezultat.Succeeded)
        {
            return StatusCode(StatusCodes.Status201Created, rezultat.Value);
        }

        return Fail(Kod(rezultat.Code), rezultat.Code, rezultat.Error);
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Policies.Catalog)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var rezultat = await _prenasochvaniya.DeleteAsync(id, cancellationToken);

        return rezultat.Succeeded
            ? NoContent()
            : Fail(StatusCodes.Status404NotFound, rezultat.Code, rezultat.Error);
    }

    /// <summary>
    /// Зает адрес и цикъл са конфликт със съществуващото състояние (409);
    /// адрес, който сочи към себе си, е грешка във въведеното (400).
    /// </summary>
    private static int Kod(string? kod) => kod switch
    {
        "redirect.from_taken" => StatusCodes.Status409Conflict,
        "redirect.cycle" => StatusCodes.Status409Conflict,
        _ => StatusCodes.Status400BadRequest,
    };
}
