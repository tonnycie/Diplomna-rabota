using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pero.Domain.Identity;
using Pero.Domain.Media;

namespace Pero.Infrastructure.Persistence.Configurations;

public class AppUserConfiguration : IEntityTypeConfiguration<AppUser>
{
    public void Configure(EntityTypeBuilder<AppUser> builder)
    {
        builder.ToTable("Users");

        builder.Property(user => user.FirstName).HasMaxLength(100);
        builder.Property(user => user.LastName).HasMaxLength(100);

        builder.HasIndex(user => user.IsActive);

        // Снимката на профила сочи файл от библиотеката. Изтритият файл
        // НЕ дърпа потребителя — просто връща вграденото SVG (решение 15).
        builder.HasOne<MediaAsset>()
            .WithMany()
            .HasForeignKey(user => user.AvatarMediaFileId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
