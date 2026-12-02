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

    public ICollection<RefreshToken> RefreshTokens { get; set; } = [];

    [NotMapped]
    public string FullName => string.Join(' ',
        new[] { FirstName, LastName }.Where(part => !string.IsNullOrWhiteSpace(part)));

    [NotMapped]
    public string AuditEntityType => AuditType;
}
