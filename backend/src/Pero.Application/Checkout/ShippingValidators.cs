using FluentValidation;
using Pero.Domain.Shipping;

namespace Pero.Application.Checkout;

/// <summary>
/// Какво приема методът на доставка (Р238, Р239).
///
/// Лошото число е 400 с грешка ДО ПОЛЕТО, не тихо поправено: отрицателна цена
/// преди ставаше нула, тоест безплатна доставка за всички, с отговор „успех“.
/// Ключовете на грешките са имената на свойствата — панелът ги приписва на
/// полетата си с `greshkiPoPoleta`.
///
/// Тук НЕ е правилото „кодът иска офис“ (`shipping.office_rule`): то е в
/// услугата, след проверката за зает код. Зает `office` без отметка за офис е
/// конфликт (409), а не грешка на отметката.
/// </summary>
public class ShippingMethodInputValidator : AbstractValidator<ShippingMethodInput>
{
    public const string KodTekst = "Кодът е от латински букви, цифри и тирета, до 40 знака.";
    public const string ImeTekst = "Името е задължително, до 120 знака.";
    public const string OpisanieTekst = "Редът под името е до 300 знака.";
    public const string PrevozvachTekst = "Превозвачът е до 60 знака.";
    public const string CenaLipsvaTekst = "Въведи цена. Нула значи безплатна доставка.";
    public const string CenaTekst = "Цената е от 0 до 999,99 €, с до две цифри след запетаята.";
    public const string PragTekst = "Прагът е от 0 до 10 000 €, с до две цифри след запетаята.";
    public const string SrokTekst = "Срокът е цяло число от 0 до 90 работни дни.";
    public const string PodredbaTekst = "Подредбата е цяло число от 0 до 9999.";
    public const string KurierTekst = "Платеното на куриера е от 0 до 999,99 €, с до две цифри след запетаята.";

    public ShippingMethodInputValidator()
    {
        // По избор: празното значи „не е въведено“ и „Печалба“ го брои за липсващо.
        RuleFor(request => request.CourierCost)
            .Must(kurier => kurier is null
                || (kurier is >= 0m and <= ShippingLimits.CenaMaks && ShippingLimits.DoDvaZnaka(kurier.Value)))
            .WithMessage(KurierTekst);

        // Нормализирането е ПРЕДИ проверката: „ OFFICE “ е кодът `office`.
        RuleFor(request => request.Code)
            .Must(kod => ShippingLimits.KodatEVaren(ShippingLimits.Kod(kod)))
            .WithMessage(KodTekst);

        RuleFor(request => request.Name)
            .Must(ime => !string.IsNullOrWhiteSpace(ime) && ime.Trim().Length <= ShippingLimits.ImeMaks)
            .WithMessage(ImeTekst);

        RuleFor(request => request.Description)
            .Must(opisanie => (opisanie?.Trim().Length ?? 0) <= ShippingLimits.OpisanieMaks)
            .WithMessage(OpisanieTekst);

        RuleFor(request => request.Carrier)
            .Must(prevozvach => (prevozvach?.Trim().Length ?? 0) <= ShippingLimits.PrevozvachMaks)
            .WithMessage(PrevozvachTekst);

        RuleFor(request => request.Price)
            .Cascade(CascadeMode.Stop)
            .NotNull().WithMessage(CenaLipsvaTekst)
            .Must(cena => cena is >= 0m and <= ShippingLimits.CenaMaks && ShippingLimits.DoDvaZnaka(cena.Value))
            .WithMessage(CenaTekst);

        // Празният праг е „общият“ и не се проверява; нулата е „винаги безплатна“.
        RuleFor(request => request.FreeOver)
            .Must(prag => prag is null
                || (prag is >= 0m and <= ShippingLimits.PragMaks && ShippingLimits.DoDvaZnaka(prag.Value)))
            .WithMessage(PragTekst);

        RuleFor(request => request.LeadTimeDaysMin)
            .Must(VSroka)
            .WithMessage(SrokTekst);

        // Разменените срокове НЕ са грешка тук: услугата вдига максимума до
        // минимума (записаното правило), а екранът го казва преди записа.
        RuleFor(request => request.LeadTimeDaysMax)
            .Must(VSroka)
            .WithMessage(SrokTekst);

        RuleFor(request => request.SortOrder)
            .InclusiveBetween(0, ShippingLimits.PodredbaMaks)
            .WithMessage(PodredbaTekst);
    }

    private static bool VSroka(int? dni) => dni is >= 0 and <= ShippingLimits.SrokMaks;
}

/// <summary>
/// Какво приема начинът на плащане. Надценката е нула или липсва (Р245):
/// екранът преди показваше „+2.00 €“ на клиента, а сумата не я съдържаше.
/// </summary>
public class PaymentMethodInputValidator : AbstractValidator<PaymentMethodInput>
{
    public const string NadcenkaTekst = "Надценката е нула: магазинът обещава, че няма такси след този екран.";

    public PaymentMethodInputValidator()
    {
        RuleFor(request => request.Code)
            .Must(kod => ShippingLimits.KodatEVaren(ShippingLimits.Kod(kod)))
            .WithMessage(ShippingMethodInputValidator.KodTekst);

        RuleFor(request => request.Name)
            .Must(ime => !string.IsNullOrWhiteSpace(ime) && ime.Trim().Length <= ShippingLimits.ImeMaks)
            .WithMessage(ShippingMethodInputValidator.ImeTekst);

        RuleFor(request => request.Description)
            .Must(opisanie => (opisanie?.Trim().Length ?? 0) <= ShippingLimits.OpisanieMaks)
            .WithMessage(ShippingMethodInputValidator.OpisanieTekst);

        RuleFor(request => request.Surcharge)
            .Must(nadcenka => nadcenka is null or 0m)
            .WithMessage(NadcenkaTekst);

        RuleFor(request => request.SortOrder)
            .InclusiveBetween(0, ShippingLimits.PodredbaMaks)
            .WithMessage(ShippingMethodInputValidator.PodredbaTekst);
    }
}
