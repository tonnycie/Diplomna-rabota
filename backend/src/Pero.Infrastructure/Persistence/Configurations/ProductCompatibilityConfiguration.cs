using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pero.Domain.Catalog;

namespace Pero.Infrastructure.Persistence.Configurations;

public class ProductCompatibilityConfiguration : IEntityTypeConfiguration<ProductCompatibility>
{
    public void Configure(EntityTypeBuilder<ProductCompatibility> builder)
    {
        builder.ToTable("ProductCompatibility");

        builder.HasKey(vrazka => new { vrazka.ProductId, vrazka.CompatibleWithProductId });

        // Обратното четене: „кои консумативи пасват на тази писалка“. Без
        // този индекс то е пълно обхождане на таблицата при всяко отваряне на
        // продуктова страница.
        builder.HasIndex(vrazka => vrazka.CompatibleWithProductId);

        builder.HasOne(vrazka => vrazka.Product)
            .WithMany()
            .HasForeignKey(vrazka => vrazka.ProductId)
            .OnDelete(DeleteBehavior.Cascade);

        // Втората страна е `NoAction` по принуда: SQL Server отказва два пътя
        // на каскада към една и съща таблица. Затова изтриването на продукт
        // изрично маха и редовете, в които той е ВТОРАТА страна — виж
        // `ProductService.DeleteAsync`. Има тест точно за това: изтрита
        // писалка отнася и реда на пълнителя, който сочи към нея.
        builder.HasOne(vrazka => vrazka.CompatibleWith)
            .WithMany()
            .HasForeignKey(vrazka => vrazka.CompatibleWithProductId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
