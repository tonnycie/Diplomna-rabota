using Pero.Application.Checkout;
using Pero.Domain.Shipping;

namespace Pero.Infrastructure.Payments;

/// <summary>
/// Наложен платеж — плащане, което става ИЗВЪН магазина, при доставката.
///
/// Нищо не се таксува тук: парите отиват у куриера. Изходът е ОДОБРЕНО,
/// защото поръчката може да тръгне веднага — куриерът ще събере сумата.
/// </summary>
public class CashOnDeliveryProvider : IPaymentProvider
{
    public bool Obsluzhva(string paymentCode) => paymentCode == PaymentCodes.NalozhenPlatezh;

    public Task<PaymentResult> ChargeAsync(
        PaymentRequest request,
        CancellationToken cancellationToken = default) =>
        // Референцията е номерът на поръчката: при офлайн плащане няма чужда
        // система, в която да се търси, и собственият номер е онова, което
        // търговецът ще сверява с разписката на куриера.
        Task.FromResult(new PaymentResult(
            PaymentOutcome.Odobreno,
            request.OrderReference,
            null));
}

/// <summary>
/// Банков превод.
///
/// Отделна реализация от наложения платеж, макар и двете да са офлайн, защото
/// ИЗХОДЪТ е различен: тук поръчката ЧАКА постъпване на сумата (Р118). Една
/// обща реализация с „ако е превод, върни чака“ би значела клас, който знае
/// кое плащане какво е — тоест същата таблица на съвместимостта, разпръсната
/// на още едно място.
/// </summary>
public class BankTransferProvider : IPaymentProvider
{
    public bool Obsluzhva(string paymentCode) => paymentCode == PaymentCodes.BankovPrevod;

    public Task<PaymentResult> ChargeAsync(
        PaymentRequest request,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(new PaymentResult(
            PaymentOutcome.Chaka,
            request.OrderReference,
            "Поръчката тръгва след постъпване на сумата. Данните за превод са в писмото."));
}
