namespace Pero.Application.Checkout;

/// <summary>
/// Един метод на доставка, както checkout-ът го рисува.
/// </summary>
/// <param name="Price">Цената СЕГА — нула, когато прагът е достигнат.</param>
/// <param name="FullPrice">
/// Цената без прага. Макетът иска зачертана цена до „Безплатна“, значи
/// пълната цена трябва да стигне до екрана, а не да се забрави.
/// </param>
/// <param name="FreeBecauseOfThreshold">
/// Защо е безплатна: заради прага или по рождение. Двете се изписват
/// различно — зачертана цена има смисъл само при първото.
/// </param>
/// <param name="DeliveryFrom">
/// Денят на доставка. КОНКРЕТНА дата, не „1–2 работни дни“ (Р108): около една
/// пета изоставят заради бавна доставка, а неизвестната доставка се чете като
/// бавна.
/// </param>
/// <param name="RequiresOffice">Иска ли избран офис, за да стане поръчката.</param>
/// <param name="Total">
/// Междинната сума плюс доставката — числото от бутона „Завърши поръчката“
/// (Р246). Сметнато тук, за да не събира браузърът.
/// </param>
/// <param name="TotalLeva">
/// Левовете на ОБЩАТА сума, сметнати от нея. Сборът от закръглените левове на
/// двете части се разминава със стотинка: 4,00 € + 1,99 € дава 11,71 лв., а
/// поръчката — 11,72 лв. (Н11).
/// </param>
/// <param name="Surcharge">
/// Надбавката на класа, която се ПЛАЩА с този метод (Р319, Р320) — вътре е в
/// `Price`; нула при безплатна доставка и без клас.
/// </param>
/// <param name="SurchargeName">Името на класа — само когато надбавката се плаща.</param>
/// <param name="VatAmount">
/// ДДС в `Total`, сметнат от сървъра (Р112) — „в т.ч. ДДС 20%: 4,30 €“ под „За
/// плащане“. Браузърът не смята данък.
/// </param>
public record ShippingOption(
    Guid Id,
    string Code,
    string Name,
    string? Description,
    string? Carrier,
    decimal Price,
    decimal PriceLeva,
    decimal FullPrice,
    bool Free,
    bool FreeBecauseOfThreshold,
    DateOnly DeliveryFrom,
    DateOnly DeliveryTo,
    bool RequiresOffice,
    decimal Total,
    decimal TotalLeva,
    decimal Surcharge = 0m,
    string? SurchargeName = null,
    decimal VatAmount = 0m);

/// <param name="IncompatibleWith">
/// Кодовете на методите на доставка, с които този начин на плащане НЕ върви
/// (Р117). Списък, не флаг: екранът трябва да може да изключи опцията в мига
/// на избора, без обиколка до сървъра.
/// </param>
/// <param name="Reason">Текстът, който се показва при несъвместимост.</param>
public record PaymentOption(
    Guid Id,
    string Code,
    string Name,
    string? Description,
    decimal Surcharge,
    IReadOnlyList<string> IncompatibleWith,
    string? Reason);

/// <summary>
/// Данъчната разбивка. Показва се на потвърждението и във фактурата, не в
/// количката: там цената е една и е с включен данък.
/// </summary>
public record VatView(decimal Rate, decimal Net, decimal Tax, decimal Gross);

/// <summary>
/// Всичко, което checkout-ът иска, за да нарисува втората си стъпка.
/// </summary>
/// <param name="Subtotal">Междинната сума от количката, с включен ДДС.</param>
/// <param name="AllFree">
/// Всички методи ли са безплатни за тази сума. Количката го ползва, за да
/// покаже „Безплатна“ вместо „на следващата стъпка“ (Р114): да се покаже
/// най-ниската цена значи число, което после расте.
/// </param>
/// <param name="EngravingExtraDays">
/// Добавката от гравирането, която Етап 10 вече смята. Тук тя най-после има
/// употреба: влиза в срока на всеки метод.
/// </param>
public record CheckoutOptions(
    decimal Subtotal,
    decimal SubtotalLeva,
    bool AllFree,
    int EngravingExtraDays,
    IReadOnlyList<ShippingOption> Shipping,
    IReadOnlyList<PaymentOption> Payment,
    VatView Vat);

/// <param name="Carrier">„Еконт“, „Спиди“ или празно за всички.</param>
/// <param name="Method">
/// Кодът на избрания метод (Р240): тогава излизат само офисите, които той
/// приема — `office` само гишета, `locker` само автомати, и само на
/// превозвача на метода, ако има такъв. Непознат код не филтрира.
/// </param>
public record OfficeQuery(string City, string? Carrier, bool? OnlyAutomats, string? Method = null);

/// <param name="OpeningHours">
/// Работното време. Най-важното поле на записа: checkout макетът казва, че то
/// е ИСТИНСКАТА причина за избора на офис и се вижда ПРЕДИ него.
/// </param>
public record OfficeView(
    Guid Id,
    string Carrier,
    string Name,
    string City,
    string Address,
    string OpeningHours,
    bool IsAutomat);
