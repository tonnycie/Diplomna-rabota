using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pero.Domain.Catalog;

namespace Pero.Infrastructure.Persistence.Configurations;

public class ProductVariantValueConfiguration : IEntityTypeConfiguration<ProductVariantValue>
{
    public void Configure(EntityTypeBuilder<ProductVariantValue> builder)
    {
        builder.ToTable("ProductVariantValues");

        // Съставен ключ: един вариант има най-много една стойност по ос.
        // „Черен лак и черен мат“ едновременно не е вариант, а грешка.
        builder.HasKey(stoynost => new { stoynost.ProductVariantId, stoynost.AttributeId });

        // Заявката на витрината: „кои варианти имат перо F“ (Етап 8).
        builder.HasIndex(stoynost => stoynost.AttributeValueId);

        builder.HasOne(stoynost => stoynost.ProductVariant)
            .WithMany(variant => variant.Values)
            .HasForeignKey(stoynost => stoynost.ProductVariantId)
            .OnDelete(DeleteBehavior.Cascade);

        // `Restrict` за атрибута и за стойността: това е Р34 на ниво база.
        // Изтриване на „дебелина на перото“, докато шест варианта стоят на
        // нея, би оставило вариантите без ос — тоест два неразличими
        // артикула. Услугата отказва с 409 преди базата.
        builder.HasOne(stoynost => stoynost.Attribute)
            .WithMany()
            .HasForeignKey(stoynost => stoynost.AttributeId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(stoynost => stoynost.AttributeValue)
            .WithMany()
            .HasForeignKey(stoynost => stoynost.AttributeValueId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
