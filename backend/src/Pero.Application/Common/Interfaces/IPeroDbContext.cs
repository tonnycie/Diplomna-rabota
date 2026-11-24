using Microsoft.EntityFrameworkCore;
using Pero.Domain.Identity;
using Pero.Domain.Settings;

namespace Pero.Application.Common.Interfaces;

public interface IPeroDbContext
{
    DbSet<AppUser> Users { get; }

    DbSet<AppRole> Roles { get; }

    DbSet<RefreshToken> RefreshTokens { get; }

    DbSet<SiteSetting> SiteSettings { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}