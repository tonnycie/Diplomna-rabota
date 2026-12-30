namespace Pero.Application.Customers;

/// <param name="Tarsene">Име, имейл или телефон — трите полета наведнъж.</param>
/// <param name="SPorachki">
/// `true` — само с поне една поръчка; `false` — само без нито една; празно —
/// всички. Три състояния, не отметка: отметката може да каже „с поръчки“, но
/// не и „без“, а точно вторите са интересните — регистрирал се е и не е
/// купил.
/// </param>
/// <param name="Aktiven">Празно значи и включените, и изключените.</param>
public record CustomerFilters(
    string? Tarsene,
    bool? SPorachki,
    bool? Aktiven,
    int Page,
    int PageSize);

/// <param name="Porachki">Броят поръчки, които влизат в оборота (Р160).</param>
/// <param name="Oborot">Сборът им.</param>
/// <param name="PoslednaPorachka">Празно значи „няма нито една“.</param>
/// <param name="NewsletterSubscribed">
/// Абониран ли е за бюлетина (задача „Потребители“, решение 10). Колоните в
/// „Клиенти“ идват с Етап 14.2 — тук само договорът се разширява.
/// </param>
/// <param name="TermsAcceptedAt">
/// Кога е приел общите условия; null значи „няма запис“ — профил отпреди
/// съгласията или създаден с покана.
/// </param>
public record CustomerRow(
    Guid Id,
    string FullName,
    string Email,
    string? Phone,
    DateTimeOffset CreatedAt,
    DateTimeOffset? LastLoginAt,
    bool EmailConfirmed,
    bool IsActive,
    int Porachki,
    decimal Oborot,
    DateTimeOffset? PoslednaPorachka,
    bool NewsletterSubscribed,
    DateTimeOffset? TermsAcceptedAt);

public record CustomerDetail(
    CustomerRow Red,
    CustomerObobshtenie Obobshtenie,
    IReadOnlyList<CustomerAdres> Adresi,
    IReadOnlyList<CustomerPorachka> Porachki);

/// <param name="Gost">
/// Броят поръчки, направени със същия имейл БЕЗ профил (Р161). Показва се
/// отделно, защото иначе числото „5 поръчки“ в детайла не би съвпадало с
/// „3 поръчки“ в списъка и единият от двата екрана би изглеждал счупен.
/// </param>
/// <param name="Otkazani">
/// Отказаните и върнатите заедно. Не влизат в оборота, но влизат тук:
/// клиент, който отказва всяка втора поръчка, е факт за търговеца.
/// </param>
public record CustomerObobshtenie(
    int Porachki,
    decimal Oborot,
    decimal Sredna,
    int Gost,
    int Otkazani,
    DateTimeOffset? Parva,
    DateTimeOffset? Posledna);

public record CustomerAdres(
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
    string? CompanyVatNumber);

/// <param name="Gost">Поръчката е правена без профил, намерена по имейла.</param>
public record CustomerPorachka(
    Guid Id,
    string Number,
    DateTimeOffset CreatedAt,
    string Status,
    string PaymentState,
    decimal Total,
    int Items,
    bool Gost);

public record SetCustomerActiveRequest(bool Active);
