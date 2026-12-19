namespace Pero.Application.Checkout;

/// <summary>Как е завършил опитът за плащане.</summary>
public enum PaymentOutcome
{
    /// <summary>Одобрено — поръчката може да тръгне.</summary>
    Odobreno,

    /// <summary>Отказано от банката. Поръчката НЕ се създава.</summary>
    Otkazano,

    /// <summary>
    /// Чака плащане. Банковият превод е тук: поръчката се приема веднага, но
    /// тръгва след постъпване на сумата (Р118).
    /// </summary>
    Chaka,
}

/// <param name="Reference">
/// Референцията на доставчика. Пази се с поръчката (Етап 13) — без нея
/// връщане на сума е ръчно търсене в чужда система.
/// </param>
/// <param name="Message">Текст за клиента при отказ; null при успех.</param>
public record PaymentResult(PaymentOutcome Outcome, string Reference, string? Message);

/// <param name="OrderReference">
/// Номерът на поръчката у НАС. Подава се на доставчика, за да може после
/// едното да се намери по другото.
/// </param>
public record PaymentRequest(decimal Amount, string Currency, string OrderReference);

/// <summary>
/// Плащането (решение Р120).
///
/// Интерфейсът е ГРАНИЦАТА, зад която Stripe би влязъл с един клас. Всичко,
/// което магазинът знае за плащането, е: сума, валута, номер на поръчка — и
/// обратно: изход, референция, съобщение. Нищо от данните на картата не минава
/// през нашия код, и това е нарочно: карта, въведена в наше поле, прави
/// магазина отговорен по PCI DSS.
///
/// Две реализации: офлайн (наложен платеж, банков превод) и симулиран ПОС.
/// Истинско плащане иска акаунт, живи ключове и уебхук — и демонстрация, която
/// зависи от чужд сървър, се проваля в деня на защитата.
/// </summary>
public interface IPaymentProvider
{
    /// <summary>Кодът на начина на плащане, който тази реализация обслужва.</summary>
    bool Obsluzhva(string paymentCode);

    Task<PaymentResult> ChargeAsync(
        PaymentRequest request,
        CancellationToken cancellationToken = default);
}
