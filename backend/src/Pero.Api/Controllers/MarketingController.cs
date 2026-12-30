using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pero.Application.Common.Models;
using Pero.Application.Email;
using Pero.Domain.Common;

namespace Pero.Api.Controllers;

/// <summary>
/// Екранът „Маркетинг → Имейли“ (решение 11): кои системни писма тръгват и
/// как изглеждат.
///
/// Политика `Orders` — администратор и управител: писмата по поръчки са
/// търговски инструмент, както купоните, и точна политика „маркетинг“ няма.
/// Редакторът пише съдържание и този екран не е негов.
/// </summary>
[Route("api/marketing/emails")]
[Authorize(Policy = Policies.Orders)]
public class MarketingController : ApiControllerBase
{
    private readonly IMarketingEmailService _pisma;

    public MarketingController(IMarketingEmailService pisma)
    {
        _pisma = pisma;
    }

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        Ok(await _pisma.ListAsync(cancellationToken));

    [HttpPost("{kind}")]
    public async Task<IActionResult> Set(
        string kind,
        SetMarketingEmailRequest request,
        CancellationToken cancellationToken) =>
        Otgovor(await _pisma.SetAsync(kind, request, cancellationToken));

    /// <summary>
    /// Писмото с ПРИМЕРНИ данни, като страница: екранът го показва в iframe.
    /// </summary>
    [HttpGet("{kind}/preview")]
    public IActionResult Preview(string kind)
    {
        var rezultat = _pisma.Preview(kind);

        return rezultat.Succeeded
            ? Content(rezultat.Value!, "text/html")
            : Otkaz(rezultat.Code, rezultat.Error);
    }

    private IActionResult Otgovor<T>(Result<T> rezultat) =>
        rezultat.Succeeded
            ? Ok(rezultat.Value)
            : Otkaz(rezultat.Code, rezultat.Error);

    private IActionResult Otkaz(string? kod, string? greshka) => kod switch
    {
        "marketing.not_found" => Fail(StatusCodes.Status404NotFound, kod, greshka),

        // 409: заявката е правилно написана, правилото я отказва — писмата за
        // сигурност не се изключват.
        "marketing.locked" => Fail(StatusCodes.Status409Conflict, kod, greshka),

        _ => Fail(StatusCodes.Status400BadRequest, kod, greshka),
    };
}
