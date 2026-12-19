using Microsoft.Extensions.Logging;
using Pero.Application.Checkout;
using Pero.Domain.Shipping;

namespace Pero.Infrastructure.Payments;

/// <summary>
/// Симулиран виртуален ПОС (решение Р120).
///
/// Истинско плащане иска акаунт, живи ключове и уебхук — и демонстрация, която
/// зависи от чужд сървър, се проваля в деня на защитата. Stripe би влязъл тук
/// като втора реализация на <see cref="IPaymentProvider"/>, без да се пипа
/// нищо друго: интерфейсът приема сума и номер на поръчка и връща изход.
///
/// Изходът се решава по ПОСЛЕДНАТА ЦИФРА на стотинките, за да може
/// демонстрацията да покаже и трите случая, без да чака случайност:
///
/// — стотинки, завършващи на 1 → ОТКАЗАНО;
/// — стотинки, завършващи на 2 → ЧАКА (3-D Secure);
/// — всичко останало → ОДОБРЕНО.
///
/// Това е правило за ДЕМОНСТРАЦИЯ и го казва на глас: клас, който решава
/// мълчаливо и изглежда като истински доставчик, е по-опасен от липсващ.
/// </summary>
public class SimulatedCardProvider : IPaymentProvider
{
    private readonly ILogger<SimulatedCardProvider> _logger;

    public SimulatedCardProvider(ILogger<SimulatedCardProvider> logger)
    {
        _logger = logger;
    }

    public bool Obsluzhva(string paymentCode) => paymentCode == PaymentCodes.Karta;

    public Task<PaymentResult> ChargeAsync(
        PaymentRequest request,
        CancellationToken cancellationToken = default)
    {
        var stotinki = (int)Math.Round(request.Amount * 100m, MidpointRounding.AwayFromZero);
        var posledna = Math.Abs(stotinki % 10);

        var referenciya = "SIM-" + Guid.CreateVersion7().ToString("N")[..12].ToUpperInvariant();

        var rezultat = posledna switch
        {
            1 => new PaymentResult(
                PaymentOutcome.Otkazano,
                referenciya,
                "Банката отказа плащането. Опитай с друга карта или избери друг начин."),

            2 => new PaymentResult(
                PaymentOutcome.Chaka,
                referenciya,
                "Плащането чака потвърждение от банката."),

            _ => new PaymentResult(PaymentOutcome.Odobreno, referenciya, null),
        };

        _logger.LogWarning(
            "СИМУЛИРАНО плащане с карта: {Suma} {Valuta} за {Porachka} → {Izhod} ({Referenciya}).",
            request.Amount,
            request.Currency,
            request.OrderReference,
            rezultat.Outcome,
            referenciya);

        return Task.FromResult(rezultat);
    }
}
