using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pero.Domain.Catalog;

namespace Pero.Infrastructure.Persistence.Configurations;

public class ProductTagConfiguration : IEntityTypeConfiguration<ProductTag>
{
    public void Configure(EntityTypeBuilder<ProductTag> builder)
    {
        builder.ToTable("ProductTags");

        builder.HasKey(vrazka => new { vrazka.ProductId, vrazka.TagId });

        // Заявката на курираните подборки: „продуктите с таг «за завършване»“.
        builder.HasIndex(vrazka => vrazka.TagId);

        builder.HasOne(vrazka => vrazka.Product)
            .WithMany()
            .HasForeignKey(vrazka => vrazka.ProductId)
            .OnDelete(DeleteBehavior.Cascade);

        // `Cascade`, не `Restrict` — тук нарочно различно от категорията и
        // атрибута. Тагът е етикет за подборка, не структурен родител:
        // махането на „Подарък за учител“ не оставя продукт без място, а без
        // една курирана подборка. Затова изтриването на таг не се отказва с
        // 409 и не се брои в `has_products`.
        builder.HasOne(vrazka => vrazka.Tag)
            .WithMany()
            .HasForeignKey(vrazka => vrazka.TagId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
