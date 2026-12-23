using Microsoft.EntityFrameworkCore;
using Pero.Application.Carts;
using Pero.Application.Common.Interfaces;
using Pero.Domain.Catalog;
using Pero.Domain.Orders;

namespace Pero.Application.Orders;

/// <param name="Kupon">Самият запис; null, когато кодът не е намерен.</param>
/// <param name="Izhod">Важи ли и колко сваля.</param>
public readonly record struct CouponCheck(Coupon? Kupon, CouponOutcome Izhod);

/// <summary>
/// Купоните, погледнати от страната на клиента.
///
/// Проверката се прави на ДВЕ места — при въвеждане на кода и пак при
/// натискане на „Завърши поръчката“ (Р134). Затова тя е ЕДИН метод, който и
/// двете викат: код, валидиран само веднъж, изтича между двете, а клиент,
/// забавил се десет минути, би поръчал с изтекъл купон.
/// </summary>
public interface ICouponService
{
    /// <summary>
    /// Важи ли кодът за тази количка. **Не записва нищо** — употребата се
    /// пише чак когато поръчката се създаде, в същата транзакция.
    /// </summary>
    Task<CouponCheck> ProveriAsync(
        string? kod,
        IReadOnlyList<CartItemView> redove,
        decimal mezhdinnaSuma,
        string imeyl,
        Guid? userId,
        CancellationToken cancellationToken = default);
}

public class CouponService : ICouponService
{
    private readonly IPeroDbContext _context;
    private readonly IDateTime _clock;

    public CouponService(IPeroDbContext context, IDateTime clock)
    {
        _context = context;
        _clock = clock;
    }

    public async Task<CouponCheck> ProveriAsync(
        string? kod,
        IReadOnlyList<CartItemView> redove,
        decimal mezhdinnaSuma,
        string imeyl,
        Guid? userId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(kod))
        {
            return new CouponCheck(null, new CouponOutcome(false, 0m, string.Empty, string.Empty));
        }

        // Кодът се пази и се сравнява с ГЛАВНИ букви: клиентът го преписва от
        // имейл или го чува по телефона, и регистърът не бива да е разлика.
        var normalen = kod.Trim().ToUpperInvariant();

        var kupon = await _context.Coupons
            .AsNoTracking()
            .FirstOrDefaultAsync(red => red.Code == normalen, cancellationToken);

        if (kupon is null)
        {
            return new CouponCheck(
                null,
                new CouponOutcome(false, 0m, "coupon.not_found", "Няма такъв код."));
        }

        var upotrebi = await BroyachiAsync(kupon.Id, imeyl, userId, cancellationToken);

        var vObhvata = await SumaVObhvataAsync(kupon, redove, mezhdinnaSuma, cancellationToken);

        var izhod = CouponRules.Proveri(
            new CouponFacts(
                kupon.Code,
                kupon.Kind,
                kupon.Value,
                kupon.MinimumSubtotal,
                kupon.ValidFrom,
                kupon.ValidTo,
                kupon.MaxRedemptions,
                kupon.MaxPerCustomer,
                kupon.Scope,
                kupon.IsActive),
            new CartFacts(mezhdinnaSuma, vObhvata, upotrebi.Obshto, upotrebi.OtKlienta),
            _clock.Now);

        return new CouponCheck(kupon, izhod);
    }

    // --- Помощници -------------------------------------------------------------

    private readonly record struct Upotrebi(int Obshto, int OtKlienta);

    /// <summary>
    /// Двата брояча с ЕДНА обиколка до базата.
    ///
    /// Таванът на клиент се чете по ИМЕЙЛ, не по `UserId`: гостът няма профил,
    /// а същият човек поръчва ту като гост, ту влязъл. Профилът се добавя към
    /// условието, не го замества — иначе влязъл клиент със сменен имейл би
    /// получил чист таван.
    /// </summary>
    private async Task<Upotrebi> BroyachiAsync(
        Guid kuponId,
        string imeyl,
        Guid? userId,
        CancellationToken cancellationToken)
    {
        var normalen = imeyl.Trim().ToUpperInvariant();

        var redove = await _context.CouponRedemptions
            .AsNoTracking()
            .Where(red => red.CouponId == kuponId)
            .Select(red => new { red.Email, red.UserId })
            .ToListAsync(cancellationToken);

        var otKlienta = redove.Count(red =>
            string.Equals(red.Email, normalen, StringComparison.OrdinalIgnoreCase)
            || (userId is not null && red.UserId == userId));

        return new Upotrebi(redove.Count, otKlienta);
    }

    /// <summary>
    /// Колко от количката ПИПА купонът.
    ///
    /// При обхват „всичко“ е цялата сума и до базата не се ходи. При категория
    /// или марка се питат продуктите на редовете — една заявка, не по една на
    /// ред.
    ///
    /// Категорията се проверява по МАТЕРИАЛИЗИРАНИЯ ПЪТ (Етап 3): купон за
    /// „Писалки“ важи и за „Писалки с перо“, защото търговецът, който пише
    /// „категория Писалки“, има предвид всичко под нея.
    /// </summary>
    private async Task<decimal> SumaVObhvataAsync(
        Coupon kupon,
        IReadOnlyList<CartItemView> redove,
        decimal mezhdinnaSuma,
        CancellationToken cancellationToken)
    {
        if (kupon.Scope == CouponScope.Vsichko || kupon.ScopeId is not { } obhvat)
        {
            return mezhdinnaSuma;
        }

        var dostapni = redove.Where(red => red.Available).ToList();

        if (dostapni.Count == 0)
        {
            return 0m;
        }

        var produkti = dostapni.Select(red => red.ProductId).Distinct().ToList();

        if (kupon.Scope == CouponScope.Marka)
        {
            var naMarkata = await _context.Products
                .AsNoTracking()
                .Where(produkt => produkti.Contains(produkt.Id) && produkt.BrandId == obhvat)
                .Select(produkt => produkt.Id)
                .ToListAsync(cancellationToken);

            return dostapni
                .Where(red => naMarkata.Contains(red.ProductId))
                .Sum(red => red.LineTotal);
        }

        var kategoriya = await _context.Categories
            .AsNoTracking()
            .Where(red => red.Id == obhvat)
            .Select(red => new { red.Id, red.Path })
            .FirstOrDefaultAsync(cancellationToken);

        if (kategoriya is null)
        {
            return 0m;
        }

        // `Path` завършва с наклонена черта, затова `StartsWith` по него хваща
        // точно поддървото и не хваща категория, чието ид започва със същите
        // цифри.
        var vKategoriyata = await _context.Products
            .AsNoTracking()
            .Where(produkt => produkti.Contains(produkt.Id))
            .Join(
                _context.Categories.AsNoTracking(),
                produkt => produkt.CategoryId,
                kat => kat.Id,
                (produkt, kat) => new { produkt.Id, kat.Path })
            .Where(dvoyka => dvoyka.Path.StartsWith(kategoriya.Path))
            .Select(dvoyka => dvoyka.Id)
            .ToListAsync(cancellationToken);

        return dostapni
            .Where(red => vKategoriyata.Contains(red.ProductId))
            .Sum(red => red.LineTotal);
    }
}
