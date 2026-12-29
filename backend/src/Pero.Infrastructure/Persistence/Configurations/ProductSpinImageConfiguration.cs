using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pero.Domain.Catalog;

namespace Pero.Infrastructure.Persistence.Configurations;

/// <summary>
/// По образеца на <see cref="ProductImageConfiguration"/>, без ролята и без
/// alt текста: кадрите от завъртането нямат нито едното, нито другото.
/// </summary>
public class ProductSpinImageConfiguration : IEntityTypeConfiguration<ProductSpinImage>
{
    public void Configure(EntityTypeBuilder<ProductSpinImage> builder)
    {
        builder.ToTable("ProductSpinImages");

        builder.HasKey(kadar => kadar.Id);

        builder.HasIndex(kadar => new { kadar.ProductId, kadar.SortOrder });

        // Без чужд ключ към `MediaAssets`, както при галерията: библиотеката
        // е обща и преживява продуктите. Индексът остава, защото „ползва ли се
        // този файл някъде“ (Р189) пита и тази таблица.
        builder.HasIndex(kadar => kadar.MediaAssetId);

        builder.HasOne(kadar => kadar.Product)
            .WithMany(produkt => produkt.SpinImages)
            .HasForeignKey(kadar => kadar.ProductId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
