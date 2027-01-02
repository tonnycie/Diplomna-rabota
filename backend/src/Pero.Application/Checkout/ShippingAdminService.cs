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
        var kod = ShippingLimits.Kod(request.Code);

        if (await _context.ShippingMethods.AnyAsync(metod => metod.Code == kod, cancellationToken))
        {
            return Result<ShippingMethodView>.Failure(
                "shipping.code_taken",
                $"Вече има метод с код „{kod}“.");
        }

        if (PravilotoZaOfisa(kod, request.RequiresOffice) is { } otkaz)
        {
            return otkaz;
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

        var kod = ShippingLimits.Kod(request.Code);

        if (kod != metod.Code && ZaklyucheniKodove.Dostavka.Contains(metod.Code))
        {
            return Result<ShippingMethodView>.Failure("shipping.code_locked", ZaklyucheniKodove.Tekst);
        }

        if (kod != metod.Code
            && await _context.ShippingMethods.AnyAsync(red => red.Code == kod, cancellationToken))
        {
            return Result<ShippingMethodView>.Failure(
                "shipping.code_taken",
                $"Вече има метод с код „{kod}“.");
        }

        if (PravilotoZaOfisa(kod, request.RequiresOffice) is { } otkaz)
        {
            return otkaz;
        }

        metod.Code = kod;
        Popalni(metod, request);
        await _context.SaveChangesAsync(cancellationToken);

        return Result<ShippingMethodView>.Success(Izgled(metod));
    }

    /// <summary>
    /// Изтриване.
    ///
    /// Метод, по който е минала поръчка, НЕ се трие (дълг 32 от Етап 11,
    /// затворен в Етап 13). Поръчката пази името и кода си преписани в
    /// собствените си полета, значи щеше да оцелее и без метода — но
    /// `ShippingMethodId` щеше да сочи в празното, а отчетът „по метод на
    /// доставка“ щеше да брои една доставка по-малко всеки път, когато
    /// търговецът разчисти списъка. Изключването (`IsActive = false`) маха
    /// метода от checkout-а и пази историята.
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

        if (await _context.Orders.AnyAsync(red => red.ShippingMethodId == id, cancellationToken))
        {
            return Result<bool>.Failure(
                "shipping.method_in_use",
                "По този метод вече има поръчки, затова не може да бъде изтрит. "
                    + "Изключете го, за да спре да се показва при поръчка.");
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
        var kod = ShippingLimits.Kod(request.Code);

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

        var kod = ShippingLimits.Kod(request.Code);

        if (kod != metod.Code && ZaklyucheniKodove.Plashtane.Contains(metod.Code))
        {
            return Result<PaymentMethodView>.Failure("payment.code_locked", ZaklyucheniKodove.Tekst);
        }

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

        // Същото правило като при доставката: платена поръчка трябва да може
        // да каже с какво е платена.
        if (await _context.Orders.AnyAsync(red => red.PaymentMethodId == id, cancellationToken))
        {
            return Result<bool>.Failure(
                "payment.method_in_use",
                "По този начин на плащане вече има поръчки, затова не може да бъде изтрит. "
                    + "Изключете го, за да спре да се показва при поръчка.");
        }

        _context.PaymentMethods.Remove(metod);
        await _context.SaveChangesAsync(cancellationToken);

        return Result<bool>.Success(true);
    }

    // --- Помощници ---------------------------------------------------------

    /// <summary>
    /// Кодовете, по които работят правилата, доставчиците и писмата (Р244).
    /// Преименуван `locker` би махнал забраната за наложен платеж мълчаливо,
    /// затова те не се сменят; редакцията на останалото е свободна.
    /// </summary>
    private static class ZaklyucheniKodove
    {
        public const string Tekst = "Правилата на магазина ползват този код и той не се сменя.";

        public static readonly HashSet<string> Dostavka =
            [ShippingCodes.DoOfis, ShippingCodes.DoAdres, ShippingCodes.DoAvtomat];

        public static readonly HashSet<string> Plashtane =
            [PaymentCodes.NalozhenPlatezh, PaymentCodes.BankovPrevod, PaymentCodes.Karta];
    }

    /// <summary>
    /// `office` и `locker` винаги искат офис, `address` — никога (Р240). Друг код
    /// решава сам. Отметката не се „поправя“: заявка, която казва обратното,
    /// се отказва, както лошото число.
    /// </summary>
    private static Result<ShippingMethodView>? PravilotoZaOfisa(string kod, bool iskaOfis) =>
        OfficeRules.IskaOfis(kod) is { } tryabva && tryabva != iskaOfis
            ? Result<ShippingMethodView>.Failure(
                "shipping.office_rule",
                tryabva ? "Този код винаги иска офис." : "Доставката до адрес не иска офис.")
            : null;

    /// <summary>
    /// Числата идват проверени от валидатора (Р239): тук няма `Math.Max`,
    /// който да превърне лошото число в безплатна доставка.
    /// </summary>
    private static void Popalni(ShippingMethod metod, ShippingMethodInput request)
    {
        metod.Name = request.Name.Trim();
        metod.Description = Podrjazan(request.Description);
        metod.Carrier = Podrjazan(request.Carrier);
        metod.Price = request.Price!.Value;
        metod.FreeOver = request.FreeOver;

        // Единственото записано изключение от „отказва, не поправя“:
        // разменени срокове биха дали прозорец наопаки („получаваш между 5 и
        // 3 ноември“), затова максимумът се вдига до минимума, а екранът го
        // казва преди записа.
        metod.LeadTimeDaysMin = request.LeadTimeDaysMin!.Value;
        metod.LeadTimeDaysMax = Math.Max(metod.LeadTimeDaysMin, request.LeadTimeDaysMax!.Value);

        metod.RequiresOffice = request.RequiresOffice;
        metod.IsActive = request.IsActive;
        metod.SortOrder = request.SortOrder;
        metod.CourierCost = request.CourierCost;
    }

    private static void PopalniPlashtane(PaymentMethod metod, PaymentMethodInput request)
    {
        metod.Name = request.Name.Trim();
        metod.Description = Podrjazan(request.Description);
        metod.Surcharge = request.Surcharge ?? 0m;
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
            metod.SortOrder,
            metod.CourierCost);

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
