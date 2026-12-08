using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pero.Domain.Catalog;

namespace Pero.Infrastructure.Persistence.Configurations;

public class ProductImageConfiguration : IEntityTypeConfiguration<ProductImage>
{
    public void Configure(EntityTypeBuilder<ProductImage> builder)
    {
        builder.ToTable("ProductImages");

        builder.HasKey(snimka => snimka.Id);

        builder.Property(snimka => snimka.AltText).HasMaxLength(300);

        builder.Property(snimka => snimka.Role)
            .HasConversion<string>()
            .HasMaxLength(24);

        builder.HasIndex(snimka => new { snimka.ProductId, snimka.SortOrder });

        // Без чужд ключ към `MediaAssets`, както при категориите, марките и
        // мострите: библиотеката е обща и преживява продуктите. Индексът
        // остава, защото Етап 13 ще пита „ползва ли се тази снимка някъде“.
        builder.HasIndex(snimka => snimka.MediaAssetId);

        builder.HasOne(snimka => snimka.Product)
            .WithMany(produkt => produkt.Images)
            .HasForeignKey(snimka => snimka.ProductId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
