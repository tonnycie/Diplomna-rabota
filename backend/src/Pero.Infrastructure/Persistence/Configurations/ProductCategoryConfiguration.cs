using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pero.Domain.Catalog;

namespace Pero.Infrastructure.Persistence.Configurations;

public class ProductCategoryConfiguration : IEntityTypeConfiguration<ProductCategory>
{
    public void Configure(EntityTypeBuilder<ProductCategory> builder)
    {
        builder.ToTable("ProductCategories");

        builder.HasKey(vrazka => new { vrazka.ProductId, vrazka.CategoryId });

        // Заявката на категорийната страница: „продуктите с връзка към тази
        // категория“ (Р229).
        builder.HasIndex(vrazka => vrazka.CategoryId);

        builder.HasOne(vrazka => vrazka.Product)
            .WithMany()
            .HasForeignKey(vrazka => vrazka.ProductId)
            .OnDelete(DeleteBehavior.Cascade);

        // `Restrict`, не `Cascade` като при таговете: категорията е
        // структурен родител и изтриването ѝ с продукти по връзка се отказва
        // с 409 — същото правило като за `Products.CategoryId`. Тиха каскада
        // тук би заобиколила отказа и би оставила продукт без място.
        builder.HasOne(vrazka => vrazka.Category)
            .WithMany()
            .HasForeignKey(vrazka => vrazka.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
