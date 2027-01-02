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
    private readonly IWaybillService _tovaritelnici;

    public OrdersAdminController(IOrderAdminService porachki, IWaybillService tovaritelnici)
    {
        _porachki = porachki;
        _tovaritelnici = tovaritelnici;
    }

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] string? q,
        [FromQuery] string? status,
        [FromQuery] string? paymentState,
        [FromQuery] string? shippingCode,
        [FromQuery] string? email,
        [FromQuery] bool trashed = false,
        [FromQuery] DateOnly? from = null,
        [FromQuery] DateOnly? to = null,
        [FromQuery] string? sort = null,
        [FromQuery] bool desc = true,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default) =>
        Ok(await _porachki.ListAsync(
            new OrderAdminFilters(
                q,
                status,
                paymentState,
                shippingCode,
                email,
                trashed,
                from,
                to,
                sort,
                desc,
                page,
                pageSize),
            cancellationToken));

    /// <summary>
    /// Броячите на табовете. Независими от филтрите, както `/api/products/counts`:
    /// числото на таба казва колко има изобщо.
    /// </summary>
    [HttpGet("counts")]
    public async Task<IActionResult> Counts(CancellationToken cancellationToken) =>
        Ok(await _porachki.CountsAsync(cancellationToken));

    /// <summary>Търсенето за филтъра „Клиент“ — по самите поръчки (решение 6).</summary>
    [HttpGet("customers")]
    public async Task<IActionResult> Customers(
        [FromQuery] string? q,
        CancellationToken cancellationToken) =>
        Ok(await _porachki.CustomersAsync(q ?? string.Empty, cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Detail(Guid id, CancellationToken cancellationToken) =>
        Otgovor(await _porachki.DetailAsync(id, cancellationToken));

    // --- Масовите действия (Етап 2) -------------------------------------------

    [HttpPost("bulk/trash")]
    public async Task<IActionResult> BulkTrash(
        BulkOrderIdsRequest request,
        CancellationToken cancellationToken) =>
        Otgovor(await _porachki.TrashAsync(request, cancellationToken));

    [HttpPost("bulk/restore")]
    public async Task<IActionResult> BulkRestore(
        BulkOrderIdsRequest request,
        CancellationToken cancellationToken) =>
        Otgovor(await _porachki.RestoreAsync(request, cancellationToken));

    [HttpPost("bulk/status")]
    public async Task<IActionResult> BulkStatus(
        BulkOrderStatusRequest request,
        CancellationToken cancellationToken) =>
        Otgovor(await _porachki.BulkStatusAsync(request, cancellationToken));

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

    /// <summary>Платеното на куриера по поръчката (Р325) — политика `Orders`, като целия детайл.</summary>
    [HttpPost("{id:guid}/courier-cost")]
    public async Task<IActionResult> CourierCost(
        Guid id,
        SetCourierCostRequest request,
        CancellationToken cancellationToken) =>
        Otgovor(await _porachki.SetCourierCostAsync(id, request, cancellationToken));

    [HttpPost("{id:guid}/notes")]
    public async Task<IActionResult> Notes(
        Guid id,
        AddOrderNoteRequest request,
        CancellationToken cancellationToken) =>
        Otgovor(await _porachki.AddNoteAsync(id, request, cancellationToken));

    /// <summary>
    /// PDF товарителницата (Р235). Първото искане я издава и записва; после
    /// се връща записаният файл — издаден документ не се издава наново.
    /// </summary>
    [HttpGet("{id:guid}/waybill")]
    public async Task<IActionResult> Waybill(Guid id, CancellationToken cancellationToken)
    {
        var rezultat = await _tovaritelnici.GetAsync(id, cancellationToken);

        if (!rezultat.Succeeded)
        {
            return Otkaz(rezultat.Code, rezultat.Error);
        }

        var fayl = rezultat.Value!;

        return File(fayl.Content, fayl.ContentType, fayl.FileName);
    }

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
        "order.invalid_transition" or "order.tracking_required" or "order.cancel_too_late"
            or "order.trashed" =>
            Fail(StatusCodes.Status409Conflict, kod, greshka),

        _ => Fail(StatusCodes.Status400BadRequest, kod, greshka),
    };
}
