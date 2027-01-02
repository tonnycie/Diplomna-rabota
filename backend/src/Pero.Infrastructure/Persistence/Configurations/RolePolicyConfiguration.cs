using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pero.Domain.Identity;

namespace Pero.Infrastructure.Persistence.Configurations;

public class RolePolicyConfiguration : IEntityTypeConfiguration<RolePolicy>
{
    public void Configure(EntityTypeBuilder<RolePolicy> builder)
    {
        builder.ToTable("RolePolicies");

        // Съставен ключ: една роля не носи едно право два пъти.
        builder.HasKey(red => new { red.RoleId, red.Policy });

        builder.Property(red => red.Policy).HasMaxLength(64);

        // Изтритата роля отнася правата си: ред „право на никого“ не значи
        // нищо, а екранът „Роли“ и без това трие само роля без потребители.
        builder.HasOne(red => red.Role)
            .WithMany(rolya => rolya.Policies)
            .HasForeignKey(red => red.RoleId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
