using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pero.Domain.Catalog;

namespace Pero.Infrastructure.Persistence.Configurations;

public class ProductLinkConfiguration : IEntityTypeConfiguration<ProductLink>
{
    public void Configure(EntityTypeBuilder<ProductLink> builder)
    {
        builder.ToTable("ProductLinks");

        // Видът е в ключа: един продукт може да е и в двата списъка (Р212), но в
        // един и същ списък само веднъж.
        builder.HasKey(vrazka => new { vrazka.ProductId, vrazka.LinkedProductId, vrazka.Kind });

        builder.Property(vrazka => vrazka.Kind).HasConversion<string>().HasMaxLength(16);

        // За чистенето при изтриване и за въпроса „кой предлага този продукт“.
        builder.HasIndex(vrazka => vrazka.LinkedProductId);

        builder.HasOne(vrazka => vrazka.Product)
            .WithMany()
            .HasForeignKey(vrazka => vrazka.ProductId)
            .OnDelete(DeleteBehavior.Cascade);

        // `NoAction` по принуда, както при съвместимостта: SQL Server отказва два
        // пътя на каскада към една таблица. Редовете, в които продуктът е
        // предложеният, ги маха `ProductService.DeleteAsync`.
        builder.HasOne(vrazka => vrazka.LinkedProduct)
            .WithMany()
            .HasForeignKey(vrazka => vrazka.LinkedProductId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
