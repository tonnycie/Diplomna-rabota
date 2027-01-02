using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Pero.Application.Common.Interfaces;
using Pero.Application.Common.Models;
using Pero.Domain.Shipping;

namespace Pero.Application.Checkout;

/// <summary>Един клас за доставка, както панелът го показва.</summary>
/// <param name="ProductCount">
/// На колко продукта е класът — за колоната в таблицата и за отказа при триене.
/// </param>
public record ShippingClassView(
    Guid Id,
    string Name,
    string? Description,
    decimal Surcharge,
    int SortOrder,
    int ProductCount);

/// <param name="Surcharge">
/// Nullable, за да се различи ЛИПСВАЩОТО от нулата (както Р239): липсващо поле в
/// JSON иначе пристига като 0 — клас без надбавка, записан с „успех“. Липсата е
/// грешка до полето; нулата е позволена.
/// </param>
public record ShippingClassInput(
    string Name,
    string? Description,
    decimal? Surcharge,
    int SortOrder);

/// <summary>Какво приема класът. Ключовете на грешките са имената на свойствата.</summary>
public class ShippingClassInputValidator : AbstractValidator<ShippingClassInput>
{
    public const string ImeTekst = "Името е задължително, до 60 знака.";
    public const string OpisanieTekst = "Описанието е до 200 знака.";
    public const string NadbavkaLipsvaTekst = "Въведи надбавка. Нула значи без надбавка.";
    public const string NadbavkaTekst = "Надбавката е от 0 до 999,99 €, с до две цифри след запетаята.";
    public const string PodredbaTekst = "Подредбата е цяло число от 0 до 9999.";

    public ShippingClassInputValidator()
    {
        RuleFor(request => request.Name)
            .Must(ime => !string.IsNullOrWhiteSpace(ime) && ime.Trim().Length <= ShippingClassLimits.ImeMaks)
            .WithMessage(ImeTekst);

        RuleFor(request => request.Description)
            .Must(opisanie => (opisanie?.Trim().Length ?? 0) <= ShippingClassLimits.OpisanieMaks)
            .WithMessage(OpisanieTekst);

        RuleFor(request => request.Surcharge)
            .Cascade(CascadeMode.Stop)
            .NotNull().WithMessage(NadbavkaLipsvaTekst)
            .Must(nadbavka => nadbavka is >= 0m and <= ShippingClassLimits.NadbavkaMaks
                && ShippingLimits.DoDvaZnaka(nadbavka.Value))
            .WithMessage(NadbavkaTekst);

        RuleFor(request => request.SortOrder)
            .InclusiveBetween(0, ShippingClassLimits.PodredbaMaks)
            .WithMessage(PodredbaTekst);
    }
}

/// <summary>Класовете за доставка (Р318): списъкът за панела и продукта, и записът.</summary>
public interface IShippingClassService
{
    Task<IReadOnlyList<ShippingClassView>> ListAsync(CancellationToken cancellationToken = default);

    Task<Result<ShippingClassView>> CreateAsync(ShippingClassInput request, CancellationToken cancellationToken = default);

    Task<Result<ShippingClassView>> UpdateAsync(Guid id, ShippingClassInput request, CancellationToken cancellationToken = default);

    Task<Result<bool>> DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}

/// <summary>
/// Класовете за доставка (Р318).
///
/// Отделна услуга от методите: читателите са различни — класовете чете и
/// редакторът (менюто в продукта), методите не. Дневникът е автоматичният
/// (`shipping_class.created` / `updated` / `deleted`), както при методите.
/// </summary>
public class ShippingClassService : IShippingClassService
{
    private readonly IPeroDbContext _context;

    public ShippingClassService(IPeroDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<ShippingClassView>> ListAsync(CancellationToken cancellationToken = default) =>
        await _context.ShippingClasses
            .AsNoTracking()
            .OrderBy(klas => klas.SortOrder)
            .ThenBy(klas => klas.Name)
            .Select(klas => new ShippingClassView(
                klas.Id,
                klas.Name,
                klas.Description,
                klas.Surcharge,
                klas.SortOrder,
                _context.ProductVariants
                    .Where(variant => variant.ShippingClassId == klas.Id)
                    .Select(variant => variant.ProductId)
                    .Distinct()
                    .Count()))
            .ToListAsync(cancellationToken);

    public async Task<Result<ShippingClassView>> CreateAsync(
        ShippingClassInput request,
        CancellationToken cancellationToken = default)
    {
        var ime = request.Name.Trim();

        if (await _context.ShippingClasses.AnyAsync(klas => klas.Name == ime, cancellationToken))
        {
            return Zaeto(ime);
        }

        var klas = new ShippingClass();

        Popalni(klas, request);
        _context.ShippingClasses.Add(klas);

        // Двама администратори с едно име едновременно: проверката горе е минала
        // и при двамата, а уникалният индекс пуска единия.
        return await ZapishiAsync(klas, ime, cancellationToken);
    }

    public async Task<Result<ShippingClassView>> UpdateAsync(
        Guid id,
        ShippingClassInput request,
        CancellationToken cancellationToken = default)
    {
        var klas = await _context.ShippingClasses.FirstOrDefaultAsync(red => red.Id == id, cancellationToken);

        if (klas is null)
        {
            return NyamaTakav<ShippingClassView>();
        }

        var ime = request.Name.Trim();

        if (await _context.ShippingClasses.AnyAsync(red => red.Id != id && red.Name == ime, cancellationToken))
        {
            return Zaeto(ime);
        }

        Popalni(klas, request);

        return await ZapishiAsync(klas, ime, cancellationToken);
    }

    /// <summary>
    /// Изтриване. Използван клас не се трие: продуктите му иначе биха загубили
    /// надбавката мълчаливо. Ако продукт вземе класа между проверката и
    /// триенето, базата отказва (`Restrict`) и отговорът пак е „ползва се“, не 500.
    /// </summary>
    public async Task<Result<bool>> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var klas = await _context.ShippingClasses.FirstOrDefaultAsync(red => red.Id == id, cancellationToken);

        if (klas is null)
        {
            return NyamaTakav<bool>();
        }

        if (await BroyProduktiAsync(id, cancellationToken) is var broy and > 0)
        {
            return Polzva(broy);
        }

        _context.ShippingClasses.Remove(klas);

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Чуждият ключ е спрял триенето: продукт е взел класа междувременно.
            // Друга причина не се крие.
            if (await BroyProduktiAsync(id, cancellationToken) is var sega and > 0)
            {
                return Polzva(sega);
            }

            throw;
        }

        return Result<bool>.Success(true);
    }

    // --- Помощници ---------------------------------------------------------------

    private async Task<Result<ShippingClassView>> ZapishiAsync(
        ShippingClass klas,
        string ime,
        CancellationToken cancellationToken)
    {
        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            if (await _context.ShippingClasses.AnyAsync(red => red.Id != klas.Id && red.Name == ime, cancellationToken))
            {
                return Zaeto(ime);
            }

            throw;
        }

        return Result<ShippingClassView>.Success(new ShippingClassView(
            klas.Id,
            klas.Name,
            klas.Description,
            klas.Surcharge,
            klas.SortOrder,
            await BroyProduktiAsync(klas.Id, cancellationToken)));
    }

    private Task<int> BroyProduktiAsync(Guid id, CancellationToken cancellationToken) =>
        _context.ProductVariants
            .Where(variant => variant.ShippingClassId == id)
            .Select(variant => variant.ProductId)
            .Distinct()
            .CountAsync(cancellationToken);

    private static void Popalni(ShippingClass klas, ShippingClassInput request)
    {
        klas.Name = request.Name.Trim();
        klas.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
        klas.Surcharge = request.Surcharge ?? 0m;
        klas.SortOrder = request.SortOrder;
    }

    private static Result<ShippingClassView> Zaeto(string ime) =>
        Result<ShippingClassView>.Failure("shipping_class.name_taken", $"Вече има клас „{ime}“.");

    private static Result<T> NyamaTakav<T>() =>
        Result<T>.Failure("shipping_class.not_found", "Няма такъв клас за доставка.");

    /// <summary>„Класът е на 12 продукта. Първо им избери друг.“ — и в единствено число.</summary>
    private static Result<bool> Polzva(int broy) =>
        Result<bool>.Failure(
            "shipping_class.in_use",
            broy == 1
                ? "Класът е на 1 продукт. Първо му избери друг."
                : $"Класът е на {broy} продукта. Първо им избери друг.");
}
