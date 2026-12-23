using Microsoft.EntityFrameworkCore;
using Pero.Application.Common.Interfaces;
using Pero.Application.Common.Models;
using Pero.Domain.Orders;

namespace Pero.Application.Orders;

/// <param name="Redemptions">
/// Колко пъти е ползван. **Чете се** от `CouponRedemptions`, не се пази като
/// поле: поле би трябвало да се обновява в същата транзакция и би се разминало
/// при първата изтрита поръчка.
/// </param>
public record CouponView(
    Guid Id,
    string Code,
    string? Name,
    string Kind,
    decimal Value,
    decimal MinimumSubtotal,
    DateTimeOffset? ValidFrom,
    DateTimeOffset? ValidTo,
    int MaxRedemptions,
    int MaxPerCustomer,
    string Scope,
    Guid? ScopeId,
    string? ScopeName,
    bool IsActive,
    int Redemptions);

public record CouponInput(
    string Code,
    string? Name,
    string Kind,
    decimal Value,
    decimal MinimumSubtotal,
    DateTimeOffset? ValidFrom,
    DateTimeOffset? ValidTo,
    int MaxRedemptions,
    int MaxPerCustomer,
    string Scope,
    Guid? ScopeId,
    bool IsActive);

/// <summary>
/// Купоните, както администраторът ги редактира.
///
/// Отделна услуга от `ICouponService` по същата причина, по която
/// `ShippingAdminService` е отделна от `CheckoutOptionsService` (Етап 11):
/// читателите са различни. Онази пита „важи ли за тази количка сега“, тази
/// пише целия запис.
/// </summary>
public interface ICouponAdminService
{
    Task<IReadOnlyList<CouponView>> ListAsync(CancellationToken cancellationToken = default);

    Task<Result<CouponView>> CreateAsync(
        CouponInput request,
        CancellationToken cancellationToken = default);

    Task<Result<CouponView>> UpdateAsync(
        Guid id,
        CouponInput request,
        CancellationToken cancellationToken = default);

    Task<Result<bool>> DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}

public class CouponAdminService : ICouponAdminService
{
    private readonly IPeroDbContext _context;

    public CouponAdminService(IPeroDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<CouponView>> ListAsync(
        CancellationToken cancellationToken = default)
    {
        var kuponi = await _context.Coupons
            .AsNoTracking()
            .OrderByDescending(red => red.CreatedAt)
            .ToListAsync(cancellationToken);

        if (kuponi.Count == 0)
        {
            return [];
        }

        // Броячите за ВСИЧКИ купони с една заявка: по една на ред значи N+1
        // обиколки до базата за екран, който се отваря цял.
        var ids = kuponi.Select(red => red.Id).ToList();

        var broyachi = await _context.CouponRedemptions
            .AsNoTracking()
            .Where(red => ids.Contains(red.CouponId))
            .GroupBy(red => red.CouponId)
            .Select(grupa => new { Kupon = grupa.Key, Broy = grupa.Count() })
            .ToDictionaryAsync(red => red.Kupon, red => red.Broy, cancellationToken);

        var imena = await ImenaNaObhvataAsync(kuponi, cancellationToken);

        return [.. kuponi.Select(kupon => Izgled(
            kupon,
            broyachi.GetValueOrDefault(kupon.Id),
            imena.GetValueOrDefault(kupon.ScopeId ?? Guid.Empty)))];
    }

    public async Task<Result<CouponView>> CreateAsync(
        CouponInput request,
        CancellationToken cancellationToken = default)
    {
        var kod = NormalenKod(request.Code);

        if (kod.Length == 0)
        {
            return Result<CouponView>.Failure("coupon.code_required", "Кодът е задължителен.");
        }

        if (!CouponRules.Validen(request.Kind, request.Value, out var prichina))
        {
            return Result<CouponView>.Failure("coupon.invalid_value", prichina);
        }

        if (await _context.Coupons.AnyAsync(red => red.Code == kod, cancellationToken))
        {
            return Result<CouponView>.Failure(
                "coupon.code_taken",
                $"Вече има купон с код „{kod}“.");
        }

        if (OtkazPoObhvat(request) is { } obhvatProblem)
        {
            return Result<CouponView>.Failure("coupon.invalid_scope", obhvatProblem);
        }

        if (OtkazPoSrok(request) is { } srokProblem)
        {
            return Result<CouponView>.Failure("coupon.invalid_period", srokProblem);
        }

        var kupon = new Coupon { Code = kod };

        Popalni(kupon, request);
        _context.Coupons.Add(kupon);
        await _context.SaveChangesAsync(cancellationToken);

        return Result<CouponView>.Success(Izgled(kupon, 0, null));
    }

    public async Task<Result<CouponView>> UpdateAsync(
        Guid id,
        CouponInput request,
        CancellationToken cancellationToken = default)
    {
        var kupon = await _context.Coupons
            .FirstOrDefaultAsync(red => red.Id == id, cancellationToken);

        if (kupon is null)
        {
            return Result<CouponView>.Failure("coupon.not_found", "Няма такъв купон.");
        }

        var kod = NormalenKod(request.Code);

        if (kod.Length == 0)
        {
            return Result<CouponView>.Failure("coupon.code_required", "Кодът е задължителен.");
        }

        if (!CouponRules.Validen(request.Kind, request.Value, out var prichina))
        {
            return Result<CouponView>.Failure("coupon.invalid_value", prichina);
        }

        if (kod != kupon.Code
            && await _context.Coupons.AnyAsync(red => red.Code == kod, cancellationToken))
        {
            return Result<CouponView>.Failure(
                "coupon.code_taken",
                $"Вече има купон с код „{kod}“.");
        }

        if (OtkazPoObhvat(request) is { } obhvatProblem)
        {
            return Result<CouponView>.Failure("coupon.invalid_scope", obhvatProblem);
        }

        if (OtkazPoSrok(request) is { } srokProblem)
        {
            return Result<CouponView>.Failure("coupon.invalid_period", srokProblem);
        }

        kupon.Code = kod;
        Popalni(kupon, request);
        await _context.SaveChangesAsync(cancellationToken);

        var broy = await _context.CouponRedemptions
            .CountAsync(red => red.CouponId == kupon.Id, cancellationToken);

        return Result<CouponView>.Success(Izgled(kupon, broy, null));
    }

    /// <summary>
    /// Изтриване.
    ///
    /// Купон с употреби НЕ се трие: употребата е ред в счетоводството на
    /// кампанията, а поръчката сочи към него. Такъв купон се ИЗКЛЮЧВА — и
    /// отказът го казва, вместо да остави търговеца да гадае.
    /// </summary>
    public async Task<Result<bool>> DeleteAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var kupon = await _context.Coupons
            .FirstOrDefaultAsync(red => red.Id == id, cancellationToken);

        if (kupon is null)
        {
            return Result<bool>.Failure("coupon.not_found", "Няма такъв купон.");
        }

        var upotrebi = await _context.CouponRedemptions
            .CountAsync(red => red.CouponId == id, cancellationToken);

        if (upotrebi > 0)
        {
            return Result<bool>.Failure(
                "coupon.in_use",
                $"Купонът е ползван {upotrebi} пъти и не може да се изтрие. Изключи го.");
        }

        _context.Coupons.Remove(kupon);
        await _context.SaveChangesAsync(cancellationToken);

        return Result<bool>.Success(true);
    }

    // --- Помощници --------------------------------------------------------------

    private static string NormalenKod(string? kod) =>
        (kod ?? string.Empty).Trim().ToUpperInvariant();

    /// <summary>
    /// Обхват „категория“ или „марка“ БЕЗ посочена категория или марка е
    /// купон, който не важи за нищо — и правилото го отказва на клиента с
    /// „кодът важи за други продукти“. По-добре да се откаже при въвеждането.
    /// </summary>
    private static string? OtkazPoObhvat(CouponInput request)
    {
        if (!CouponScope.Vsichki.Contains(request.Scope, StringComparer.Ordinal))
        {
            return "Обхватът е всичко, категория или марка.";
        }

        return request.Scope != CouponScope.Vsichko && request.ScopeId is null
            ? "Избери категорията или марката, за която важи купонът."
            : null;
    }

    /// <summary>
    /// Срок наопаки („от 31 декември до 1 декември“) е купон, който не важи
    /// нито един ден. Отказът при въвеждането спестява кампания, пусната по
    /// имейл и мъртва по рождение.
    /// </summary>
    private static string? OtkazPoSrok(CouponInput request) =>
        request.ValidFrom is { } ot && request.ValidTo is { } do_ && do_.Date < ot.Date
            ? "Краят на срока е преди началото му."
            : null;

    private static void Popalni(Coupon kupon, CouponInput request)
    {
        kupon.Name = string.IsNullOrWhiteSpace(request.Name) ? null : request.Name.Trim();
        kupon.Kind = request.Kind;
        kupon.Value = request.Value;
        kupon.MinimumSubtotal = Math.Max(0m, request.MinimumSubtotal);
        kupon.ValidFrom = request.ValidFrom;
        kupon.ValidTo = request.ValidTo;
        kupon.MaxRedemptions = Math.Max(0, request.MaxRedemptions);
        kupon.MaxPerCustomer = Math.Max(0, request.MaxPerCustomer);
        kupon.Scope = request.Scope;
        kupon.ScopeId = request.Scope == CouponScope.Vsichko ? null : request.ScopeId;
        kupon.IsActive = request.IsActive;
    }

    /// <summary>
    /// Имената на категориите и марките в обхвата — за да показва екранът
    /// „Писалки“, а не ид.
    /// </summary>
    private async Task<Dictionary<Guid, string>> ImenaNaObhvataAsync(
        IReadOnlyList<Coupon> kuponi,
        CancellationToken cancellationToken)
    {
        var kategorii = kuponi
            .Where(red => red.Scope == CouponScope.Kategoriya && red.ScopeId is not null)
            .Select(red => red.ScopeId!.Value)
            .Distinct()
            .ToList();

        var marki = kuponi
            .Where(red => red.Scope == CouponScope.Marka && red.ScopeId is not null)
            .Select(red => red.ScopeId!.Value)
            .Distinct()
            .ToList();

        var imena = new Dictionary<Guid, string>();

        if (kategorii.Count > 0)
        {
            var redove = await _context.Categories
                .AsNoTracking()
                .Where(red => kategorii.Contains(red.Id))
                .Select(red => new { red.Id, red.Name })
                .ToListAsync(cancellationToken);

            foreach (var red in redove)
            {
                imena[red.Id] = red.Name;
            }
        }

        if (marki.Count > 0)
        {
            var redove = await _context.Brands
                .AsNoTracking()
                .Where(red => marki.Contains(red.Id))
                .Select(red => new { red.Id, red.Name })
                .ToListAsync(cancellationToken);

            foreach (var red in redove)
            {
                imena[red.Id] = red.Name;
            }
        }

        return imena;
    }

    private static CouponView Izgled(Coupon kupon, int upotrebi, string? imeNaObhvata) =>
        new(
            kupon.Id,
            kupon.Code,
            kupon.Name,
            kupon.Kind,
            kupon.Value,
            kupon.MinimumSubtotal,
            kupon.ValidFrom,
            kupon.ValidTo,
            kupon.MaxRedemptions,
            kupon.MaxPerCustomer,
            kupon.Scope,
            kupon.ScopeId,
            imeNaObhvata,
            kupon.IsActive,
            upotrebi);
}
