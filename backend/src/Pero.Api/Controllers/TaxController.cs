using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pero.Application.Common.Models;
using Pero.Application.Taxes;
using Pero.Domain.Common;

namespace Pero.Api.Controllers;

/// <summary>
/// „Данъци“ (Р321–Р324). Политика `Admin`: ставката на ДДС пипа всяка нова поръчка,
/// а данъчните години — ориентира в „Печалба“. Без логика: кодовете са от услугата.
/// </summary>
[Route("api/tax")]
[Authorize(Policy = Policies.Admin)]
public class TaxController : ApiControllerBase
{
    private readonly ITaxService _danatsi;

    public TaxController(ITaxService danatsi)
    {
        _danatsi = danatsi;
    }

    [HttpGet("settings")]
    public async Task<IActionResult> Settings(CancellationToken cancellationToken) =>
        Ok(await _danatsi.SettingsAsync(cancellationToken));

    [HttpPut("vat")]
    public async Task<IActionResult> Vat(TaxVatRequest request, CancellationToken cancellationToken) =>
        Otgovor(await _danatsi.SetVatAsync(request, cancellationToken));

    [HttpPut("years/{year:int}")]
    public async Task<IActionResult> Year(int year, TaxYearRequest request, CancellationToken cancellationToken) =>
        Otgovor(await _danatsi.SetYearAsync(year, request, cancellationToken));

    [HttpDelete("years/{year:int}")]
    public async Task<IActionResult> DeleteYear(int year, CancellationToken cancellationToken) =>
        Otgovor(await _danatsi.DeleteYearAsync(year, cancellationToken));

    private IActionResult Otgovor(Result<TaxSettingsView> rezultat) =>
        rezultat.Succeeded
            ? Ok(rezultat.Value)
            : Fail(StatusCodes.Status400BadRequest, rezultat.Code, rezultat.Error);
}
