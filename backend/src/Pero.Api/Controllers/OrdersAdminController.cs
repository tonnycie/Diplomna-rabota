using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pero.Application.Common.Models;
using Pero.Application.Orders;
using Pero.Domain.Common;

namespace Pero.Api.Controllers;

/// <summary>
/// Обработката на поръчките от панела (Етап 13).
///
/// Политика `Orders`: администратор и управител (Р157). Редакторът пише
/// съдържание, а поръчките носят имена, адреси и телефони.
///
/// Пътят е `/api/orders/admin`, а не `/api/admin/orders`: поръчката е едно
/// нещо с две врати, и адресът го казва. Представката `admin` идва след
/// предмета, както при `/api/products` и каталожните екрани.
/// </summary>
[Route("api/orders/admin")]
[Authorize(Policy = Policies.Orders)]
public class OrdersAdminController : ApiControllerBase
{
    private readonly IOrderAdminService _porachki;

    public OrdersAdminController(IOrderAdminService porachki)
    {
        _porachki = porachki;
    }

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] string? q,
        [FromQuery] string? status,
        [FromQuery] string? paymentState,
        [FromQuery] string? shippingCode,
        [FromQuery] DateOnly? from,
        [FromQuery] DateOnly? to,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default) =>
        Ok(await _porachki.ListAsync(
            new OrderAdminFilters(q, status, paymentState, shippingCode, from, to, page, pageSize),
            cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Detail(Guid id, CancellationToken cancellationToken) =>
        Otgovor(await _porachki.DetailAsync(id, cancellationToken));

    [HttpPost("{id:guid}/status")]
    public async Task<IActionResult> Status(
        Guid id,
        ChangeOrderStatusRequest request,
        CancellationToken cancellationToken) =>
        Otgovor(await _porachki.ChangeStatusAsync(id, request, cancellationToken));

    [HttpPost("{id:guid}/payment-status")]
    public async Task<IActionResult> PaymentStatus(
        Guid id,
        ChangePaymentStateRequest request,
        CancellationToken cancellationToken) =>
        Otgovor(await _porachki.ChangePaymentStateAsync(id, request, cancellationToken));

    [HttpPost("{id:guid}/tracking")]
    public async Task<IActionResult> Tracking(
        Guid id,
        SetTrackingRequest request,
        CancellationToken cancellationToken) =>
        Otgovor(await _porachki.SetTrackingAsync(id, request, cancellationToken));

    [HttpPost("{id:guid}/notes")]
    public async Task<IActionResult> Notes(
        Guid id,
        AddOrderNoteRequest request,
        CancellationToken cancellationToken) =>
        Otgovor(await _porachki.AddNoteAsync(id, request, cancellationToken));

    private IActionResult Otgovor<T>(Result<T> rezultat) =>
        rezultat.Succeeded
            ? Ok(rezultat.Value)
            : Otkaz(rezultat.Code, rezultat.Error);

    private IActionResult Otkaz(string? kod, string? greshka) => kod switch
    {
        "order.not_found" => Fail(StatusCodes.Status404NotFound, kod, greshka),

        // 409, не 400: заявката е валидна, състоянието на поръчката я отказва.
        // Екранът показва това съобщение до бутона, затова съобщението казва
        // КАКВО да се направи вместо това.
        "order.invalid_transition" or "order.tracking_required" or "order.cancel_too_late" =>
            Fail(StatusCodes.Status409Conflict, kod, greshka),

        _ => Fail(StatusCodes.Status400BadRequest, kod, greshka),
    };
}
