using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pero.Domain.Carts;

namespace Pero.Infrastructure.Persistence.Configurations;

public class CartItemConfiguration : IEntityTypeConfiguration<CartItem>
{
    public void Configure(EntityTypeBuilder<CartItem> builder)
    {
        builder.ToTable("CartItems");

        builder.Property(red => red.EngravingText).HasMaxLength(200);

        builder.Property(red => red.PriceAtAdd).HasPrecision(18, 2);

        // Решение Р98, изказано в СХЕМАТА, а не само в кода: вариантът и
        // текстът за гравиране заедно правят реда уникален. Две гравирания с
        // различен текст са два реда; едно и също — едно количество.
        //
        // `HasFilter(null)` НЕ е излишно. EF Core сам слага
        // `WHERE [EngravingText] IS NOT NULL` на всеки уникален индекс с
        // nullable колона — и така изважда от защитата точно честия случай:
        // реда БЕЗ гравиране. Дефектът щеше да се види едва когато една и съща
        // негравирана писалка се появи два пъти в една количка.
        //
        // SQL Server брои null за стойност в уникален индекс, значи без филтър
        // уникалността важи и за негравираните редове.
        builder.HasIndex(red => new { red.CartId, red.ProductVariantId, red.EngravingText })
            .IsUnique()
            .HasFilter(null);

        builder.HasOne(red => red.Cart)
            .WithMany(kolichka => kolichka.Items)
            .HasForeignKey(red => red.CartId)
            .OnDelete(DeleteBehavior.Cascade);

        // ФИЗИЧЕСКИ изтрит вариант отнася реда: ред, който сочи към
        // несъществуващ вариант, няма откъде да вземе име, снимка и цена, а
        // количката нарочно не ги пази (вж. CartItem). Количката не е
        // документ — поръчката е, и тя ще пази всичко като стойности
        // (решение 3 от домейн модела).
        //
        // Това НЕ противоречи на Р104. Там става дума за продукт, който е
        // СКРИТ или СВАЛЕН от продажба — редът му остава видим и неактивен, с
        // казана причина, защото данните му още съществуват. Двата случая се
        // различават по това дали има какво да се покаже.
        builder.HasOne(red => red.ProductVariant)
            .WithMany()
            .HasForeignKey(red => red.ProductVariantId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
