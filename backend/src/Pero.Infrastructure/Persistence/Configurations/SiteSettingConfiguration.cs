using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pero.Domain.Settings;

namespace Pero.Infrastructure.Persistence.Configurations;

public class SiteSettingConfiguration : IEntityTypeConfiguration<SiteSetting>
{
    public void Configure(EntityTypeBuilder<SiteSetting> builder)
    {
        builder.ToTable("SiteSettings");

        builder.HasKey(setting => setting.Key);

        builder.Property(setting => setting.Key).HasMaxLength(100);
        builder.Property(setting => setting.Value).HasMaxLength(2000);
    }
}