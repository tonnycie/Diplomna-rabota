using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pero.Domain.Catalog;

namespace Pero.Infrastructure.Persistence.Configurations;

public class ProductPriceHistoryConfiguration : IEntityTypeConfiguration<ProductPriceHistory>
{
    public void Configure(EntityTypeBuilder<ProductPriceHistory> builder)
    {
        builder.ToTable("ProductPriceHistory");

        builder.HasKey(red => red.Id);

        builder.Property(red => red.Price).HasPrecision(18, 2);
        builder.Property(red => red.SalePrice).HasPrecision(18, 2);

        // Заявката на Етап 8: „най-ниската цена на този вариант за последните
        // 30 дни“. Низходящо по дата, защото четенето винаги гледа назад от
        // днес.
        builder.HasIndex(red => new { red.ProductVariantId, red.ChangedAt })
            .IsDescending(false, true);

        builder.HasOne(red => red.ProductVariant)
            .WithMany()
            .HasForeignKey(red => red.ProductVariantId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
