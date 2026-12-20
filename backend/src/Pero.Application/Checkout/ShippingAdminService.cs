using Microsoft.EntityFrameworkCore;
using Pero.Application.Common.Interfaces;
using Pero.Application.Common.Models;
using Pero.Domain.Shipping;

namespace Pero.Application.Checkout;

/// <summary>
/// Методите на доставка и плащане, както администраторът ги редактира.
///
/// Отделна услуга от `CheckoutOptionsService` по същата причина, по която
/// `UserService` е отделна от `AccountService` (Етап 9): читателите са
/// различни. Тук се пише цялата схема; там се чете онова, което клиентът може
/// да избере, с цени и дати за неговата количка.
/// </summary>
public interface IShippingAdminService
{
    Task<IReadOnlyList<ShippingMethodView>> ShippingAsync(CancellationToken cancellationToken = default);

    Task<Result<ShippingMethodView>> CreateShippingAsync(
        ShippingMethodInput request,
        CancellationToken cancellationToken = default);

    Task<Result<ShippingMethodView>> UpdateShippingAsync(
        Guid id,
        ShippingMethodInput request,
        CancellationToken cancellationToken = default);

    Task<Result<bool>> DeleteShippingAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PaymentMethodView>> PaymentAsync(CancellationToken cancellationToken = default);

    Task<Result<PaymentMethodView>> CreatePaymentAsync(
        PaymentMethodInput request,
        CancellationToken cancellationToken = default);

    Task<Result<PaymentMethodView>> UpdatePaymentAsync(
        Guid id,
        PaymentMethodInput request,
        CancellationToken cancellationToken = default);

    Task<Result<bool>> DeletePaymentAsync(Guid id, CancellationToken cancellationToken = default);
}

public class ShippingAdminService : IShippingAdminService
{
    private readonly IPeroDbContext _context;

    public ShippingAdminService(IPeroDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<ShippingMethodView>> ShippingAsync(
        CancellationToken cancellationToken = default) =>
        await _context.ShippingMethods
            .AsNoTracking()
            .OrderBy(metod => metod.SortOrder)
            .ThenBy(metod => metod.Name)
            .Select(metod => Izgled(metod))
            .ToListAsync(cancellationToken);

    public async Task<Result<ShippingMethodView>> CreateShippingAsync(
        ShippingMethodInput request,
        CancellationToken cancellationToken = default)
    {
        var kod = request.Code.Trim().ToLowerInvariant();

        if (await _context.ShippingMethods.AnyAsync(metod => metod.Code == kod, cancellationToken))
        {
            return Result<ShippingMethodView>.Failure(
                "shipping.code_taken",
                $"Вече има метод с код „{kod}“.");
        }

        var metod = new ShippingMethod { Code = kod };

        Popalni(metod, request);
        _context.ShippingMethods.Add(metod);
        await _context.SaveChangesAsync(cancellationToken);

        return Result<ShippingMethodView>.Success(Izgled(metod));
    }

    public async Task<Result<ShippingMethodView>> UpdateShippingAsync(
        Guid id,
        ShippingMethodInput request,
        CancellationToken cancellationToken = default)
    {
        var metod = await _context.ShippingMethods
            .FirstOrDefaultAsync(red => red.Id == id, cancellationToken);

        if (metod is null)
        {
            return Result<ShippingMethodView>.Failure(
                "shipping.not_found",
                "Няма такъв метод на доставка.");
        }

        var kod = request.Code.Trim().ToLowerInvariant();

        if (kod != metod.Code
            && await _context.ShippingMethods.AnyAsync(red => red.Code == kod, cancellationToken))
        {
            return Result<ShippingMethodView>.Failure(
                "shipping.code_taken",
                $"Вече има метод с код „{kod}“.");
        }

        metod.Code = kod;
        Popalni(metod, request);
        await _context.SaveChangesAsync(cancellationToken);

        return Result<ShippingMethodView>.Success(Izgled(metod));
    }

    /// <summary>
    /// Изтриване.
    ///
    /// Докато поръчките ги няма (Етап 13), методът се трие свободно. Тогава
    /// тук влиза отказ `shipping.method_in_use`: поръчка, чийто метод е
    /// изтрит, не може да каже как е доставена — а тя е документ.
    /// </summary>
    public async Task<Result<bool>> DeleteShippingAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var metod = await _context.ShippingMethods
            .FirstOrDefaultAsync(red => red.Id == id, cancellationToken);

        if (metod is null)
        {
            return Result<bool>.Failure("shipping.not_found", "Няма такъв метод на доставка.");
        }

        _context.ShippingMethods.Remove(metod);
        await _context.SaveChangesAsync(cancellationToken);

        return Result<bool>.Success(true);
    }

    public async Task<IReadOnlyList<PaymentMethodView>> PaymentAsync(
        CancellationToken cancellationToken = default) =>
        await _context.PaymentMethods
            .AsNoTracking()
            .OrderBy(metod => metod.SortOrder)
            .ThenBy(metod => metod.Name)
            .Select(metod => IzgledNaPlashtane(metod))
            .ToListAsync(cancellationToken);

    public async Task<Result<PaymentMethodView>> CreatePaymentAsync(
        PaymentMethodInput request,
        CancellationToken cancellationToken = default)
    {
        var kod = request.Code.Trim().ToLowerInvariant();

        if (await _context.PaymentMethods.AnyAsync(metod => metod.Code == kod, cancellationToken))
        {
            return Result<PaymentMethodView>.Failure(
                "payment.code_taken",
                $"Вече има начин на плащане с код „{kod}“.");
        }

        var metod = new PaymentMethod { Code = kod };

        PopalniPlashtane(metod, request);
        _context.PaymentMethods.Add(metod);
        await _context.SaveChangesAsync(cancellationToken);

        return Result<PaymentMethodView>.Success(IzgledNaPlashtane(metod));
    }

    public async Task<Result<PaymentMethodView>> UpdatePaymentAsync(
        Guid id,
        PaymentMethodInput request,
        CancellationToken cancellationToken = default)
    {
        var metod = await _context.PaymentMethods
            .FirstOrDefaultAsync(red => red.Id == id, cancellationToken);

        if (metod is null)
        {
            return Result<PaymentMethodView>.Failure(
                "payment.not_found",
                "Няма такъв начин на плащане.");
        }

        var kod = request.Code.Trim().ToLowerInvariant();

        if (kod != metod.Code
            && await _context.PaymentMethods.AnyAsync(red => red.Code == kod, cancellationToken))
        {
            return Result<PaymentMethodView>.Failure(
                "payment.code_taken",
                $"Вече има начин на плащане с код „{kod}“.");
        }

        metod.Code = kod;
        PopalniPlashtane(metod, request);
        await _context.SaveChangesAsync(cancellationToken);

        return Result<PaymentMethodView>.Success(IzgledNaPlashtane(metod));
    }

    public async Task<Result<bool>> DeletePaymentAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var metod = await _context.PaymentMethods
            .FirstOrDefaultAsync(red => red.Id == id, cancellationToken);

        if (metod is null)
        {
            return Result<bool>.Failure("payment.not_found", "Няма такъв начин на плащане.");
        }

        _context.PaymentMethods.Remove(metod);
        await _context.SaveChangesAsync(cancellationToken);

        return Result<bool>.Success(true);
    }

    // --- Помощници ---------------------------------------------------------

    private static void Popalni(ShippingMethod metod, ShippingMethodInput request)
    {
        metod.Name = request.Name.Trim();
        metod.Description = Podrjazan(request.Description);
        metod.Carrier = Podrjazan(request.Carrier);
        metod.Price = Math.Max(0m, request.Price);
        metod.FreeOver = request.FreeOver is { } prag ? Math.Max(0m, prag) : null;

        // Минимумът не може да е над максимума: разменени числа биха дали
        // прозорец наопаки („получаваш между 5 и 3 ноември“).
        metod.LeadTimeDaysMin = Math.Max(0, request.LeadTimeDaysMin);
        metod.LeadTimeDaysMax = Math.Max(metod.LeadTimeDaysMin, request.LeadTimeDaysMax);

        metod.RequiresOffice = request.RequiresOffice;
        metod.IsActive = request.IsActive;
        metod.SortOrder = request.SortOrder;
    }

    private static void PopalniPlashtane(PaymentMethod metod, PaymentMethodInput request)
    {
        metod.Name = request.Name.Trim();
        metod.Description = Podrjazan(request.Description);
        metod.Surcharge = Math.Max(0m, request.Surcharge);
        metod.IsActive = request.IsActive;
        metod.SortOrder = request.SortOrder;
    }

    private static string? Podrjazan(string? stoynost) =>
        string.IsNullOrWhiteSpace(stoynost) ? null : stoynost.Trim();

    private static ShippingMethodView Izgled(ShippingMethod metod) =>
        new(
            metod.Id,
            metod.Code,
            metod.Name,
            metod.Description,
            metod.Carrier,
            metod.Price,
            metod.FreeOver,
            metod.LeadTimeDaysMin,
            metod.LeadTimeDaysMax,
            metod.RequiresOffice,
            metod.IsActive,
            metod.SortOrder);

    private static PaymentMethodView IzgledNaPlashtane(PaymentMethod metod) =>
        new(
            metod.Id,
            metod.Code,
            metod.Name,
            metod.Description,
            metod.Surcharge,
            metod.IsActive,
            metod.SortOrder);
}
