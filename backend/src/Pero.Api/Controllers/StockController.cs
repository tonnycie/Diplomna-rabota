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
        [FromQuery] bool withoutCost = false,
        CancellationToken cancellationToken = default) =>
        Ok(await _sklad.ListAsync(
            new StockFilters(q, lowStock, outOfStock, page, pageSize, withoutCost),
            cancellationToken));

    /// <summary>Доставната цена на варианта (Р327) — политика `Orders`, като целия „Склад“.</summary>
    [HttpGet("{productVariantId:guid}/cost")]
    public async Task<IActionResult> Cost(Guid productVariantId, CancellationToken cancellationToken)
    {
        var rezultat = await _sklad.CostAsync(productVariantId, cancellationToken);

        return rezultat.Succeeded
            ? Ok(rezultat.Value)
            : Fail(StatusCodes.Status404NotFound, rezultat.Code, rezultat.Error);
    }

    [HttpPut("{productVariantId:guid}/cost")]
    public async Task<IActionResult> SetCost(
        Guid productVariantId,
        SetStockCostRequest request,
        CancellationToken cancellationToken)
    {
        var rezultat = await _sklad.SetCostAsync(productVariantId, request, cancellationToken);

        return rezultat.Succeeded
            ? Ok(rezultat.Value)
            : Fail(
                rezultat.Code == "stock.variant_not_found" ? StatusCodes.Status404NotFound : StatusCodes.Status400BadRequest,
                rezultat.Code,
                rezultat.Error);
    }

    [HttpGet("{productVariantId:guid}/movements")]
    public async Task<IActionResult> Movements(
        Guid productVariantId,
        CancellationToken cancellationToken) =>
        Ok(await _sklad.MovementsAsync(productVariantId, cancellationToken));

    /// <summary>
    /// Корекция: подава се ПРЕБРОЕНОТО на рафта (Р205), не разликата и не числото
    /// за продажба. Запазеното в поръчки го вади сървърът.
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

    /// <summary>Получена стока: бройките се добавят (Р209).</summary>
    [HttpPost("{productVariantId:guid}/receive")]
    public async Task<IActionResult> Receive(
        Guid productVariantId,
        ReceiveStockRequest request,
        CancellationToken cancellationToken) =>
        Otgovor(await _sklad.ReceiveAsync(productVariantId, request, cancellationToken));

    /// <summary>Доставчиците за списъка в „Получена стока“.</summary>
    [HttpGet("/api/suppliers")]
    public async Task<IActionResult> Suppliers(CancellationToken cancellationToken) =>
        Ok(await _sklad.SuppliersAsync(cancellationToken));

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
        StockMovementCodes.NegativeResult
            or StockMovementCodes.BelowReserved
            or StockMovementCodes.Changed
            or StockMovementCodes.NotTracked =>
            Fail(StatusCodes.Status409Conflict, kod, greshka),

        _ => Fail(StatusCodes.Status400BadRequest, kod, greshka),
    };
}
