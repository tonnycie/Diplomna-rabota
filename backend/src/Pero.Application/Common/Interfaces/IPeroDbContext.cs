using Microsoft.EntityFrameworkCore;
using Pero.Domain.Audit;
using Pero.Domain.Email;
using Pero.Domain.Identity;
using Pero.Domain.Settings;

namespace Pero.Application.Common.Interfaces;

public interface IPeroDbContext
{
    DbSet<AppUser> Users { get; }

    DbSet<AppRole> Roles { get; }

    DbSet<RefreshToken> RefreshTokens { get; }

    DbSet<SiteSetting> SiteSettings { get; }

    DbSet<AuditLog> AuditLogs { get; }

    DbSet<OutboxEmail> EmailOutbox { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
