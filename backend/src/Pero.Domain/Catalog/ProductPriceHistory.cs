namespace Pero.Domain.Catalog;

/// <summary>
/// История на цените на вариант (решения Р45 и Р203).
///
/// Защо съществува: зачертаната цена е законно изискване, не дизайнерски
/// елемент. Тя се показва само когато редовната е най-ниската от последните
/// поне 30 дни, а намалението не трае повече от месец. Проучването е
/// категорично: „системата пази история на цените по продукт. Зачертаната
/// цена се показва САМО когато правилото за 30 дни е изпълнено изчислително —
/// не по ръчна преценка“.
///
/// Пише се от Етап 5, чете се от Етап 7–8. Същият аргумент като `UrlRedirect`
/// в Етап 3: наваксване няма. Цената от миналия месец не може да се
/// възстанови после.
///
/// Редът казва какво е ЗАПИСАНО, а не какво е важало: насрочена промоция
/// започва и свършва сама, без нов ред. Важалата цена се смята от реда и
/// периода му в <see cref="PriceTimeline"/> (Р203).
///
/// На ВАРИАНТ, не на продукт: зачертаната цена се показва за избрания
/// вариант, а два варианта на един продукт имат различни цени и различни
/// промоции.
///
/// Append-only, затова без `BaseEntity` — няма `UpdatedAt`, защото няма
/// update. Същото като `AuditLogs`, `MediaRenditions` и `UrlRedirects`.
/// </summary>
public class ProductPriceHistory
{
    public Guid Id { get; set; }

    public Guid ProductVariantId { get; set; }

    public ProductVariant? ProductVariant { get; set; }

    /// <summary>Редовната цена, записана в този момент.</summary>
    public decimal Price { get; set; }

    /// <summary>Промоционалната, ако е имало. Празно значи „без промоция“.</summary>
    public decimal? SalePrice { get; set; }

    /// <summary>
    /// Периодът на промоцията (Р203). Празно значи „без граница“, но при ред
    /// отпреди M0020 значи и „никой не го е пазил“.
    /// </summary>
    public DateTimeOffset? SaleStartsAt { get; set; }

    public DateTimeOffset? SaleEndsAt { get; set; }

    public DateTimeOffset ChangedAt { get; set; }

    /// <summary>
    /// Кой е сменил цената. Без чужд ключ към потребителите, както в
    /// `AuditLogs`: записът трябва да преживее изтриването на профила.
    /// </summary>
    public Guid? ChangedByUserId { get; set; }

    /// <summary>
    /// Единственият начин да се направи ред: взима цената и периода от самия
    /// вариант, за да не може никое от местата, които пишат, да забрави периода.
    /// Извиква се СЛЕД промяната на варианта.
    /// </summary>
    public static ProductPriceHistory Of(
        ProductVariant variant, DateTimeOffset changedAt, Guid? changedByUserId) =>
        new ProductPriceHistory
        {
            Id = Guid.CreateVersion7(),
            ProductVariantId = variant.Id,
            Price = variant.Price,
            SalePrice = variant.SalePrice,
            SaleStartsAt = variant.SaleStartsAt,
            SaleEndsAt = variant.SaleEndsAt,
            ChangedAt = changedAt,
            ChangedByUserId = changedByUserId,
        };
}
