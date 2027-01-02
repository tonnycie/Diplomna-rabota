using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.AspNetCore.Identity;
using Pero.Domain.Common;

namespace Pero.Domain.Identity;

public class AppUser : IdentityUser<Guid>, IAuditable
{
    /// <summary>
    /// Името на вида в дневника. Константа, за да може да се подаде и когато
    /// няма инстанция — например при неуспешен вход с непознат имейл.
    /// </summary>
    public const string AuditType = "user";

    public string? FirstName { get; set; }

    public string? LastName { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? LastLoginAt { get; set; }

    public bool IsActive { get; set; } = true;

    /// <summary>
    /// Снимката на профила — файл от медийната библиотека (задача
    /// „Потребители“, решение 15). Null значи вграденото SVG „човече“;
    /// изтрит файл също става null (SetNull в конфигурацията).
    /// </summary>
    public Guid? AvatarMediaFileId { get; set; }

    /// <summary>
    /// Кога са приети общите условия (решение 10). Null за профили отпреди
    /// промяната и за създадените с покана — панелът пише „няма запис“.
    /// </summary>
    public DateTimeOffset? TermsAcceptedAt { get; set; }

    public DateTimeOffset? PrivacyAcceptedAt { get; set; }

    public bool NewsletterSubscribed { get; set; }

    /// <summary>
    /// Кога последно е пратено писмо за потвърждение на имейла (Етап 9).
    /// Нужно е, за да има „изпрати пак“ праг: без него бутонът е машина за
    /// разпращане към чужда пощенска кутия. `null` значи „нито веднъж“ —
    /// такива са всички профили, създадени с покана от администратор.
    /// </summary>
    public DateTimeOffset? EmailConfirmationSentAt { get; set; }

    public ICollection<RefreshToken> RefreshTokens { get; set; } = [];

    /// <summary>
    /// Статично, за да може същата логика да се ползва и в EF проекция.
    /// `FullName` е `[NotMapped]` и не се превежда в SQL — а списъкът на
    /// потребителите го иска за всеки ред.
    /// </summary>
    public static string BuildFullName(string? firstName, string? lastName) =>
        string.Join(' ',
            new[] { firstName, lastName }.Where(part => !string.IsNullOrWhiteSpace(part)));

    [NotMapped]
    public string FullName => BuildFullName(FirstName, LastName);

    [NotMapped]
    public string AuditEntityType => AuditType;
}
