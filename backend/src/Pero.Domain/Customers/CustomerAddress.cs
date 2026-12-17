using Pero.Domain.Common;
using Pero.Domain.Identity;

namespace Pero.Domain.Customers;

/// <summary>
/// Един адрес от адресната книга на клиента (решение Р86).
///
/// Няколко адреса, а не един на профил: домашният адрес и офисът на куриера са
/// различни записи, не редакция един на друг. Клиент, който има само едно поле
/// за адрес, го пренаписва при всяка поръчка до друго място — и губи
/// предишното.
///
/// Данните за фактуриране живеят ТУК, а не на профила (Р87): един клиент
/// поръчва и лично, и за фирмата си, и това са два адреса с различни данни.
/// Отделна таблица „фактурни профили“ би значела трети обект, който плащането
/// трябва да свърже с четвърти.
///
/// Наследява <see cref="BaseEntity"/>, защото адресът СЕ редактира. Поръчката
/// обаче ще го пази като стойности, не като връзка (решение 3 от домейн
/// модела): изтрит адрес не бива да променя стара поръчка.
/// </summary>
public class CustomerAddress : BaseEntity, IAuditable
{
    public const string AuditType = "customer_address";

    public Guid UserId { get; set; }

    public AppUser? User { get; set; }

    /// <summary>
    /// Името, което клиентът дава на адреса: „Вкъщи“, „Офис“, „При мама“.
    /// Негово е, не наше — затова е свободен текст, а не списък.
    /// </summary>
    public string Label { get; set; } = string.Empty;

    /// <summary>
    /// Получателят може да е друг човек: подарък се праща на този, за когото е.
    /// </summary>
    public string RecipientName { get; set; } = string.Empty;

    /// <summary>Куриерът го иска, затова е на адреса, не на профила.</summary>
    public string Phone { get; set; } = string.Empty;

    public string Country { get; set; } = "България";

    public string City { get; set; } = string.Empty;

    public string PostalCode { get; set; } = string.Empty;

    public string Line1 { get; set; } = string.Empty;

    public string? Line2 { get; set; }

    /// <summary>
    /// Два отделни флага, не един „по подразбиране“ (Р86): адресът за доставка
    /// и адресът за фактуриране често са различни, а един флаг би принудил
    /// клиента да избира кое от двете му трябва повече.
    /// </summary>
    public bool IsDefaultShipping { get; set; }

    public bool IsDefaultBilling { get; set; }

    // --- Юридическо лице ---------------------------------------------------

    /// <summary>
    /// Отметката решава кои полета са задължителни за фактуриране. Полетата
    /// остават записани и след свалянето ѝ: клиент, който е сгрешил отметката,
    /// не бива да губи ЕИК-а си.
    /// </summary>
    public bool IsCompany { get; set; }

    public string? CompanyName { get; set; }

    /// <summary>ЕИК по Търговския закон.</summary>
    public string? CompanyRegistrationNumber { get; set; }

    /// <summary>
    /// ДДС номерът е НЕЗАДЪЛЖИТЕЛЕН дори за фирма: не всяка фирма е
    /// регистрирана по ДДС, а поле, което иска нещо несъществуващо, спира
    /// поръчката.
    /// </summary>
    public string? CompanyVatNumber { get; set; }

    /// <summary>Материално отговорно лице — фактурата го иска.</summary>
    public string? CompanyResponsiblePerson { get; set; }

    public int SortOrder { get; set; }

    public string AuditEntityType => AuditType;
}
