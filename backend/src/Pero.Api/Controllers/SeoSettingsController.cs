using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pero.Application.Common.Models;
using Pero.Application.Seo;
using Pero.Domain.Common;
using Pero.Domain.Seo;

namespace Pero.Api.Controllers;

/// <summary>
/// SEO настройките (Ф1.4, Етап 6).
///
/// Настройките искат политика `Admin`, не `Catalog`: шаблонът за заглавие
/// важи за целия магазин и една грешка в него пипа всяка страница наведнъж.
/// Управителят променя мета полетата на своя продукт; шаблоните са настройка
/// на сайта.
///
/// Прегледът обаче е за всеки от екипа — той само показва как би изглеждало
/// заглавието. Затова политиката на класа е по-ниската (`Staff`), а по-високата
/// стои на двете крайни точки за настройките: ASP.NET изисква И двете, тъй че
/// обратното (`Admin` на класа) би заключило и прегледа.
/// </summary>
[Route("api/seo")]
[Authorize(Policy = Policies.Staff)]
public class SeoSettingsController : ApiControllerBase
{
    private readonly ISeoSettingsService _nastroyki;

    public SeoSettingsController(ISeoSettingsService nastroyki)
    {
        _nastroyki = nastroyki;
    }

    [HttpGet("settings")]
    [Authorize(Policy = Policies.Admin)]
    public async Task<IActionResult> Get(CancellationToken cancellationToken) =>
        Ok(await _nastroyki.GetAsync(cancellationToken));

    [HttpPut("settings")]
    [Authorize(Policy = Policies.Admin)]
    public async Task<IActionResult> Set(
        SeoSettingsRequest request,
        CancellationToken cancellationToken)
    {
        var rezultat = await _nastroyki.SetAsync(request, cancellationToken);

        return rezultat.Succeeded
            ? Ok(rezultat.Value)
            : Fail(StatusCodes.Status400BadRequest, rezultat.Code, rezultat.Error);
    }

    /// <summary>
    /// Как изглежда страницата с текущите шаблони. Екранът го показва с
    /// истински продукт: „{{name}} — {{brand}}“ не казва нищо за това дали
    /// заглавието ще е четимо.
    /// </summary>
    [HttpGet("preview")]
    public async Task<IActionResult> Preview(
        [FromQuery] string kind,
        [FromQuery] Guid? id,
        CancellationToken cancellationToken)
    {
        if (!Enum.TryParse<SeoPageKind>(kind, ignoreCase: true, out var vid))
        {
            return Fail(
                StatusCodes.Status400BadRequest,
                "seo.unknown_page_kind",
                $"Непознат вид страница: „{kind}“.");
        }

        var rezultat = await _nastroyki.PreviewAsync(vid, id, cancellationToken);

        return rezultat.Succeeded
            ? Ok(rezultat.Value)
            : Fail(StatusCodes.Status404NotFound, rezultat.Code, rezultat.Error);
    }
}
