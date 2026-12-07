using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pero.Domain.Media;

namespace Pero.Infrastructure.Persistence.Configurations;

public class MediaRenditionConfiguration : IEntityTypeConfiguration<MediaRendition>
{
    public void Configure(EntityTypeBuilder<MediaRendition> builder)
    {
        builder.ToTable("MediaRenditions");

        builder.HasKey(versiya => versiya.Id);

        builder.Property(versiya => versiya.Variant).HasMaxLength(16).IsRequired();
        builder.Property(versiya => versiya.Format).HasMaxLength(16).IsRequired();
        builder.Property(versiya => versiya.StoredPath).HasMaxLength(512).IsRequired();

        // Една версия на вариант и формат. Без това повторното генериране
        // след смяна на размерите оставя стария ред до новия и панелът
        // показва два пъти „gallery“.
        builder.HasIndex(versiya => new { versiya.MediaAssetId, versiya.Variant, versiya.Format })
            .IsUnique();
    }
}
