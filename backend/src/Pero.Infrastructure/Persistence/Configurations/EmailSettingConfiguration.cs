using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pero.Domain.Email;

namespace Pero.Infrastructure.Persistence.Configurations;

public class EmailSettingConfiguration : IEntityTypeConfiguration<EmailSetting>
{
    public void Configure(EntityTypeBuilder<EmailSetting> builder)
    {
        builder.ToTable("EmailSettings");

        // Видът Е ключът, както при SiteSettings: един ред на вид, а редът
        // се намира точно по него при всяко нареждане на писмо.
        builder.HasKey(setting => setting.Kind);

        builder.Property(setting => setting.Kind).HasMaxLength(64);
    }
}
