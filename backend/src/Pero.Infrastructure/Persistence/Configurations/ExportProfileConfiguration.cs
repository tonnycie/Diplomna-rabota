using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pero.Domain.Exports;

namespace Pero.Infrastructure.Persistence.Configurations;

public class ExportProfileConfiguration : IEntityTypeConfiguration<ExportProfile>
{
    public void Configure(EntityTypeBuilder<ExportProfile> builder)
    {
        builder.ToTable("ExportProfiles");

        builder.HasKey(profil => profil.Id);

        builder.Property(profil => profil.Name)
            .HasMaxLength(ExportProfile.NameMaxLength)
            .IsRequired();

        // Като низ, както всички изброими: дневникът и ръчната заявка ги
        // четат без речник.
        builder.Property(profil => profil.Template)
            .HasConversion<string>()
            .HasMaxLength(24)
            .IsRequired();

        builder.Property(profil => profil.Format)
            .HasConversion<string>()
            .HasMaxLength(24)
            .IsRequired();

        builder.Property(profil => profil.ColumnsJson).IsRequired();
        builder.Property(profil => profil.FiltersJson).IsRequired();

        // Списъкът в прозореца се чете по име; имената не са уникални
        // нарочно — два профила „Счетоводство“ са объркване, но не грешка,
        // която базата трябва да спира.
        builder.HasIndex(profil => profil.Name);
    }
}
