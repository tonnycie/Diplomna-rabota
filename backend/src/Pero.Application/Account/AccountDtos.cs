namespace Pero.Application.Account;

/// <summary>
/// Профилът, както го вижда собственикът му. Няма роля, няма състояние
/// „активен“, няма последен вход: това са данни за администратора, а клиентът
/// гледа своя профил, не чужд запис.
/// </summary>
public record AccountProfile(
    string Email,
    string Username,
    string? FirstName,
    string? LastName,
    string? Phone,

    // Потвърден ли е имейлът. Витрината показва напомняне, когато не е (Р85):
    // потвърждението не е врата, но е нужно за писмата по поръчките.
    bool EmailConfirmed,

    // Може ли да се поиска ново писмо сега, или прагът още не е минал.
    bool CanResendConfirmation,

    // Съгласията и бюлетинът (решение 10). Null значи „няма запис“ — профил
    // отпреди промяната или създаден с покана.
    DateTimeOffset? TermsAcceptedAt,
    DateTimeOffset? PrivacyAcceptedAt,
    bool NewsletterSubscribed,

    // Снимката на профила (решение 15) — „Моят профил“ в панела я показва
    // и сменя. Null значи вграденото SVG.
    Guid? AvatarMediaFileId,

    DateTimeOffset CreatedAt);

/// <summary>
/// Редакция на профила. Имейлът НЕ е тук: смяната му иска потвърждение на
/// новия адрес и отмяна на сесиите, тоест е отделно действие с друга тежест —
/// и влиза в Етап 24 заедно с останалите права по GDPR. Потребителското име
/// също е отделно действие (`PUT /api/account/username`) — то е вход.
/// </summary>
public class UpdateProfileRequest
{
    public string? FirstName { get; set; }

    public string? LastName { get; set; }

    public string? Phone { get; set; }

    /// <summary>
    /// Null значи „без промяна“: стар клиент, който не праща полето, не бива
    /// мълчаливо да отпише човека от бюлетина.
    /// </summary>
    public bool? NewsletterSubscribed { get; set; }
}

/// <summary>
/// Смяна на потребителското име — САМО от самия човек (решение 5): пътят
/// работи върху ид-то от токена и друг профил няма как да бъде посочен.
/// </summary>
public class ChangeUsernameRequest
{
    public string Username { get; set; } = string.Empty;
}

/// <summary>Смяна на снимката от „Моят профил“ в панела (решение 15).</summary>
public class ChangeAvatarRequest
{
    /// <summary>Null маха снимката — връща вграденото SVG.</summary>
    public Guid? AvatarMediaFileId { get; set; }
}

/// <summary>
/// Един адрес от книгата. `ReadyForShipping` и `ReadyForBilling` идват
/// изчислени от <see cref="Pero.Domain.Customers.AddressRules"/>: витрината не
/// бива да преписва правилото, а плащането в Етап 12 ще го пита.
/// </summary>
public record CustomerAddressItem(
    Guid Id,
    string Label,
    string RecipientName,
    string Phone,
    string Country,
    string City,
    string PostalCode,
    string Line1,
    string? Line2,
    bool IsDefaultShipping,
    bool IsDefaultBilling,
    bool IsCompany,
    string? CompanyName,
    string? CompanyRegistrationNumber,
    string? CompanyVatNumber,
    string? CompanyResponsiblePerson,
    int SortOrder,
    bool ReadyForShipping,
    bool ReadyForBilling,

    // Какво липсва за фактуриране, по имена на полета. Изброяване, не
    // „невалиден адрес“ — същото правило като при публикуването (Р42).
    IReadOnlyList<string> MissingForBilling);

/// <summary>Създаване и редакция на адрес — една форма за двете.</summary>
public class AddressInput
{
    public string Label { get; set; } = string.Empty;

    public string RecipientName { get; set; } = string.Empty;

    public string Phone { get; set; } = string.Empty;

    public string Country { get; set; } = "България";

    public string City { get; set; } = string.Empty;

    public string PostalCode { get; set; } = string.Empty;

    public string Line1 { get; set; } = string.Empty;

    public string? Line2 { get; set; }

    public bool IsCompany { get; set; }

    public string? CompanyName { get; set; }

    public string? CompanyRegistrationNumber { get; set; }

    public string? CompanyVatNumber { get; set; }

    public string? CompanyResponsiblePerson { get; set; }
}

/// <summary>
/// Кой адрес е по подразбиране. Две отделни отметки, не една (Р86): адресът
/// за доставка и този за фактуриране често са различни, а едно поле би
/// принудило клиента да избира кое от двете му трябва повече.
/// </summary>
public class SetDefaultAddressRequest
{
    public bool Shipping { get; set; }

    public bool Billing { get; set; }
}
