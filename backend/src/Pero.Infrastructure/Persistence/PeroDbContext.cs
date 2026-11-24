using System.Reflection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Pero.Application.Common.Interfaces;
using Pero.Domain.Common;
using Pero.Domain.Identity;
using Pero.Domain.Settings;

namespace Pero.Infrastructure.Persistence;

public class PeroDbContext : IdentityDbContext<AppUser, AppRole, Guid>, IPeroDbContext
{
    private readonly IDateTime _clock;

    public PeroDbContext(DbContextOptions<PeroDbContext> options, IDateTime clock)
        : base(options)
    {
        _clock = clock;
    }

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<SiteSetting> SiteSettings => Set<SiteSetting>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());

        // По-четими имена вместо AspNetUserRoles и компания — ERD-то в дипломната
        // работа става разбираемо без обяснения.
        builder.Entity<IdentityUserRole<Guid>>().ToTable("UserRoles");
        builder.Entity<IdentityUserClaim<Guid>>().ToTable("UserClaims");
        builder.Entity<IdentityUserLogin<Guid>>().ToTable("UserLogins");
        builder.Entity<IdentityUserToken<Guid>>().ToTable("UserTokens");
        builder.Entity<IdentityRoleClaim<Guid>>().ToTable("RoleClaims");
    }

    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        foreach (var entry in ChangeTracker.Entries<BaseEntity>())
        {
            if (entry.State == EntityState.Added)
            {
                entry.Entity.CreatedAt = _clock.Now;
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.UpdatedAt = _clock.Now;
            }
        }

        return await base.SaveChangesAsync(cancellationToken);
    }
}