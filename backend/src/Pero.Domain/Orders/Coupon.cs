using Pero.Domain.Common;

namespace Pero.Domain.Orders;

/// <summary>
/// Купон (решения Р131–Р133).
///
/// Трите тавана са независими и всеки има своя причина да съществува:
/// `MaxRedemptions` пази кампанията от изтичане във форум, `MaxPerCustomer`
/// пази от един клиент, който поръчва двайсет пъти, а срокът пази от купон,
/// който някой намира в стар имейл след две години.
/// </summary>
public class Coupon : BaseEntity, IAuditable
{
    public const string AuditType = "coupon";

    /// <summary>
    /// Кодът. Пази се с ГЛАВНИ букви и се сравнява така: клиентът го преписва
    /// от имейл или го чува по телефона, и регистърът не бива да е разлика.
    /// </summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>Вътрешно име за панела: „Коледа 2026“. Клиентът не го вижда.</summary>
    public string? Name { get; set; }

    /// <summary>Процент или сума (`CouponKind`).</summary>
    public string Kind { get; set; } = CouponKind.Procent;

    /// <summary>Дроб при процент (0,15), евро при сума.</summary>
    public decimal Value { get; set; }

    /// <summary>Праг; нула значи „няма праг“.</summary>
    public decimal MinimumSubtotal { get; set; }

    public DateTimeOffset? ValidFrom { get; set; }

    /// <summary>До кога, ВКЛЮЧИТЕЛНО: купон „до 31 декември“ важи целия ден.</summary>
    public DateTimeOffset? ValidTo { get; set; }

    /// <summary>Таван общо; нула значи „без таван“.</summary>
    public int MaxRedemptions { get; set; }

    /// <summary>Таван на клиент; нула значи „без таван“.</summary>
    public int MaxPerCustomer { get; set; }

    /// <summary>Всичко, категория или марка (`CouponScope`).</summary>
    public string Scope { get; set; } = CouponScope.Vsichko;

    /// <summary>Коя категория или марка, когато обхватът не е „всичко“.</summary>
    public Guid? ScopeId { get; set; }

    public bool IsActive { get; set; } = true;

    public string AuditEntityType => AuditType;
}

/// <summary>
/// Употреба на купон.
///
/// **Append-only** — не наследява `BaseEntity` (правило 11 от домейн модела):
/// редът се създава и не се редактира. Затова няма `UpdatedAt`.
///
/// Броячите на употребите се ЧЕТАТ оттук, не се пазят като поле в `Coupons`.
/// Поле би трябвало да се обновява в същата транзакция и би се разминало при
/// първата изтрита поръчка; `COUNT(*)` върху индексирана колона не се
/// разминава никога.
/// </summary>
public class CouponRedemption
{
    public Guid Id { get; set; }

    public Guid CouponId { get; set; }

    public Guid OrderId { get; set; }

    /// <summary>Клиентът, ако е влязъл.</summary>
    public Guid? UserId { get; set; }

    /// <summary>
    /// Имейлът. **Той е ключът за тавана на клиент**, не `UserId`: гостът няма
    /// профил, а същият човек поръчва ту като гост, ту влязъл.
    /// </summary>
    public string Email { get; set; } = string.Empty;

    /// <summary>Колко е свалил купонът в тази поръчка.</summary>
    public decimal Amount { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
