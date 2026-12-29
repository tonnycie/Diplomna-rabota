using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pero.Domain.Catalog;

namespace Pero.Infrastructure.Persistence.Configurations;

public class ProductBrandConfiguration : IEntityTypeConfiguration<ProductBrand>
{
    public void Configure(EntityTypeBuilder<ProductBrand> builder)
    {
        builder.ToTable("ProductBrands");

        builder.HasKey(vrazka => new { vrazka.ProductId, vrazka.BrandId });

        // Заявката на марковата страница: „продуктите с връзка към тази
        // марка“ (Р229).
        builder.HasIndex(vrazka => vrazka.BrandId);

        builder.HasOne(vrazka => vrazka.Product)
            .WithMany()
            .HasForeignKey(vrazka => vrazka.ProductId)
            .OnDelete(DeleteBehavior.Cascade);

        // `Restrict`, не `Cascade` като при таговете: марката е структурен
        // родител и изтриването ѝ с продукти по връзка се отказва с 409 —
        // същото правило като за `Products.BrandId` (вж. коментара в
        // ProductTagConfiguration защо тагът е различен).
        builder.HasOne(vrazka => vrazka.Brand)
            .WithMany()
            .HasForeignKey(vrazka => vrazka.BrandId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
