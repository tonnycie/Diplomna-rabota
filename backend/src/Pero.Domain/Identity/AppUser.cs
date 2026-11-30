using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.AspNetCore.Identity;

namespace Pero.Domain.Identity;

public class AppUser : IdentityUser<Guid>
{
    public string? FirstName { get; set; }

    public string? LastName { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? LastLoginAt { get; set; }

    public bool IsActive { get; set; } = true;

    public ICollection<RefreshToken> RefreshTokens { get; set; } = [];

    [NotMapped]
    public string FullName => string.Join(' ',
        new[] { FirstName, LastName }.Where(part => !string.IsNullOrWhiteSpace(part)));
}