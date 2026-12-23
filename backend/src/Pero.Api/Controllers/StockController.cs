using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pero.Application.Common.Models;
using Pero.Application.Stock;
using Pero.Domain.Common;
using Pero.Domain.Stock;

namespace Pero.Api.Controllers;

/// <summary>
/// Складът (Етап 13).
///
/// Политика `Orders`, не `Staff`: наличността е търговско число — тя решава
/// какво се продава и какво не. Редакторът пише съдържание и няма работа с
/// бройките, а за каталожните екрани наличността си остава четима през
/// `/api/products`.
/// </summary>
[Route("api/stock")]
[Authorize(Policy = Policies.Orders)]
public class StockController : ApiControllerBase
{
    private readonly IStockService _sklad;

    public StockController(IStockService sklad)
    {
        _sklad = sklad;
    }

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] string? q,
        [FromQuery] bool lowStock,
        [FromQuery] bool outOfStock,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default) =>
        Ok(await _sklad.ListAsync(
            new StockFilters(q, lowStock, outOfStock, page, pageSize),
            cancellationToken));

    [HttpGet("{productVariantId:guid}/movements")]
    public async Task<IActionResult> Movements(
        Guid productVariantId,
        CancellationToken cancellationToken) =>
        Ok(await _sklad.MovementsAsync(productVariantId, cancellationToken));

    /// <summary>
    /// Корекция: подава се ЖЕЛАНАТА наличност (Р144).
    ///
    /// Тялото иска `newStock`, не `delta` — нарочно, и това е видимо в самото
    /// име: човек, който брои склада, знае колко е преброил, не колко е
    /// разликата.
    /// </summary>
    [HttpPost("{productVariantId:guid}/adjust")]
    public async Task<IActionResult> Adjust(
        Guid productVariantId,
        AdjustStockRequest request,
        CancellationToken cancellationToken) =>
        Otgovor(await _sklad.AdjustAsync(productVariantId, request, cancellationToken));

    [HttpPost("{productVariantId:guid}/write-off")]
    public async Task<IActionResult> WriteOff(
        Guid productVariantId,
        WriteOffStockRequest request,
        CancellationToken cancellationToken) =>
        Otgovor(await _sklad.WriteOffAsync(productVariantId, request, cancellationToken));

    /// <summary>Вариантите под прага, подредени по спешност — и за таблото в Етап 14.</summary>
    [HttpGet("low")]
    public async Task<IActionResult> Low(CancellationToken cancellationToken) =>
        Ok(await _sklad.LowStockAsync(cancellationToken));

    private IActionResult Otgovor<T>(Result<T> rezultat) =>
        rezultat.Succeeded
            ? Ok(rezultat.Value)
            : Otkaz(rezultat.Code, rezultat.Error);

    private IActionResult Otkaz(string? kod, string? greshka) => kod switch
    {
        "stock.variant_not_found" => Fail(StatusCodes.Status404NotFound, kod, greshka),

        // 409, не 400: заявката е наред, но състоянието на склада не я
        // позволява. Разликата личи и в екрана — 400 се чете като „сбъркал
        // си полето“, а тук полето е вярно.
        StockMovementCodes.NegativeResult => Fail(StatusCodes.Status409Conflict, kod, greshka),

        _ => Fail(StatusCodes.Status400BadRequest, kod, greshka),
    };
}
