using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pero.Domain.Catalog;

namespace Pero.Infrastructure.Persistence.Configurations;

public class BundleConfiguration : IEntityTypeConfiguration<Bundle>
{
    public void Configure(EntityTypeBuilder<Bundle> builder)
    {
        // Границите на процента и в базата, не само в кода (Р218): намаление
        // 250 % би стигнало до магазина като цена под нулата, а заявка, която
        // подмине валидатора, не бива да може да го запише.
        builder.ToTable("Bundles", tablica => tablica.HasCheckConstraint(
            "CK_Bundles_PrimaryDiscountPercent",
            "[PrimaryDiscountPercent] >= 0 AND [PrimaryDiscountPercent] <= 100"));

        builder.Property(bandal => bandal.Title).HasMaxLength(200).IsRequired();

        // Низ, не число, както при купоните: дневникът и базата се четат с
        // очи, а „1“ не казва нищо (поуката от Д16).
        builder.Property(bandal => bandal.Status).HasMaxLength(16).IsRequired();
    }
}

public class BundleItemConfiguration : IEntityTypeConfiguration<BundleItem>
{
    public void Configure(EntityTypeBuilder<BundleItem> builder)
    {
        builder.ToTable("BundleItems", tablica => tablica.HasCheckConstraint(
            "CK_BundleItems_DiscountPercent",
            "[DiscountPercent] >= 0 AND [DiscountPercent] <= 100"));

        // Продукт влиза в бъндъл ВЕДНЪЖ (Р219): ключът го пази, не услугата.
        builder.HasKey(red => new { red.BundleId, red.ProductId });

        // За „в кои бъндъли е този продукт“ — пита се при изтриване и при
        // правилото „не съдържа продукт, към който е закачен“.
        builder.HasIndex(red => red.ProductId);

        builder.HasOne(red => red.Bundle)
            .WithMany(bandal => bandal.Items)
            .HasForeignKey(red => red.BundleId)
            .OnDelete(DeleteBehavior.Cascade);

        // Двете каскади минават: по един път към всяка таблица (за разлика от
        // `ProductLinks`, където и двете страни сочат към `Products`).
        builder.HasOne(red => red.Product)
            .WithMany()
            .HasForeignKey(red => red.ProductId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class ProductBundleConfiguration : IEntityTypeConfiguration<ProductBundle>
{
    public void Configure(EntityTypeBuilder<ProductBundle> builder)
    {
        builder.ToTable("ProductBundles");

        // Бъндълът виси на страницата на продукта веднъж — дублите ги пази
        // ключът, по същата причина като в състава.
        builder.HasKey(red => new { red.ProductId, red.BundleId });

        // За „кои продукти съдържат този бъндъл“ — колоната в списъка на
        // мениджъра и чистенето при изтриване на бъндъл.
        builder.HasIndex(red => red.BundleId);

        builder.HasOne(red => red.Product)
            .WithMany()
            .HasForeignKey(red => red.ProductId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(red => red.Bundle)
            .WithMany()
            .HasForeignKey(red => red.BundleId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
