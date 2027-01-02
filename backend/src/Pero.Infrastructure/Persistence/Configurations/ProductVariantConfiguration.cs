using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pero.Domain.Catalog;
using Pero.Domain.Stock;

namespace Pero.Infrastructure.Persistence.Configurations;

public class ProductVariantConfiguration : IEntityTypeConfiguration<ProductVariant>
{
    public void Configure(EntityTypeBuilder<ProductVariant> builder)
    {
        builder.ToTable("ProductVariants", tablica =>
        {
            // Последната преграда (Р206): и заявка, която подмине `StockLedger`, не
            // може да свали бройките под нулата.
            tablica.HasCheckConstraint("CK_ProductVariants_Stock", "[Stock] >= 0");

            // Немереното е празно, не нула (Р214): нула грама би стигнала до
            // товарителницата като истинско тегло.
            tablica.HasCheckConstraint(
                "CK_ProductVariants_WeightGrams", "[WeightGrams] IS NULL OR [WeightGrams] > 0");
            tablica.HasCheckConstraint(
                "CK_ProductVariants_Razmeri",
                "([LengthCm] IS NULL OR [LengthCm] > 0)"
                + " AND ([WidthCm] IS NULL OR [WidthCm] > 0)"
                + " AND ([HeightCm] IS NULL OR [HeightCm] > 0)");

            // Непознатата доставна цена е празна, не нула (Р327): нулата в
            // „Печалба“ би изглеждала като стока, получена даром.
            tablica.HasCheckConstraint(
                "CK_ProductVariants_CostPrice", "[CostPrice] IS NULL OR [CostPrice] > 0");
        });

        builder.HasKey(variant => variant.Id);

        builder.Property(variant => variant.Sku).HasMaxLength(ProductVariant.SkuMaxLength);
        builder.Property(variant => variant.Gtin).HasMaxLength(Gtin.MaxLength);
        builder.Property(variant => variant.Mpn).HasMaxLength(ProductVariant.MpnMaxLength);

        // Подразбирането е за редовете отпреди M0021: без него колоната идва с
        // нули и целият магазин спира да се следи.
        builder.Property(variant => variant.TrackStock).HasDefaultValue(true);

        builder.Property(variant => variant.StockStatus)
            .HasConversion<string>()
            .HasMaxLength(16)
            .HasDefaultValue(StockStatus.OutOfStock);

        // 450 знака е таванът за индексирана колона в SQL Server. Четирите
        // оси на `VariantAxisKey.MaxAxes` дават най-много 263 — таванът на
        // осите пази и този индекс.
        builder.Property(variant => variant.AxisKey).HasMaxLength(450).IsRequired();

        builder.Property(variant => variant.Price).HasPrecision(18, 2);
        builder.Property(variant => variant.SalePrice).HasPrecision(18, 2);

        // Един знак след запетаята, до 99 999,9 (Р214).
        builder.Property(variant => variant.LengthCm).HasPrecision(6, 1);
        builder.Property(variant => variant.WidthCm).HasPrecision(6, 1);
        builder.Property(variant => variant.HeightCm).HasPrecision(6, 1);

        builder.Property(variant => variant.CostPrice).HasPrecision(18, 4);

        // Артикулният номер е видим на страницата и влиза във фийдовете
        // (Етап 21), значи е уникален в целия магазин, не в продукта.
        //
        // ФИЛТРИРАН индекс, защото номерът е празен при чернова: SQL Server
        // брои два NULL-а за еднакви в уникален индекс, тоест без филтъра
        // магазинът би допускал точно една чернова без номер.
        builder.HasIndex(variant => variant.Sku)
            .IsUnique()
            .HasFilter("[Sku] IS NOT NULL");

        // Един баркод е една стока (Р210). Филтриран по същата причина.
        builder.HasIndex(variant => variant.Gtin)
            .IsUnique()
            .HasFilter("[Gtin] IS NOT NULL");

        // Сърцевината на решение Р39: едно съчетание — един вариант. Два
        // варианта „черен лак + перо F“ биха минали всяка проверка в
        // услугата при две едновременни заявки, а магазинът би продавал един
        // артикул под две имена, с две наличности.
        //
        // Пази и продукта без оси: неговият подпис е празен низ, значи втори
        // такъв вариант би се ударил в същия индекс.
        builder.HasIndex(variant => new { variant.ProductId, variant.AxisKey }).IsUnique();

        builder.HasIndex(variant => new { variant.ProductId, variant.SortOrder });

        // Указател към ред от галерията на продукта. Без чужд ключ: SQL Server
        // отказва два пътя на каскада към една таблица (продукт → варианти и
        // продукт → снимки), а услугата и без това изчиства указателя, когато
        // снимката излезе от галерията.
        builder.HasIndex(variant => variant.ProductImageId);

        // Цената в картата и ценовият филтър минават през АКТИВНИТЕ варианти
        // на продукта: „от 249,00 €“ е най-малката цена сред тях (Р69).
        // Цената е в индекса, не само в ключа, за да не се чете редът.
        builder.HasIndex(variant => new { variant.ProductId, variant.IsActive, variant.Price });

        builder.HasOne(variant => variant.Product)
            .WithMany(produkt => produkt.Variants)
            .HasForeignKey(variant => variant.ProductId)
            .OnDelete(DeleteBehavior.Cascade);

        // Без каскада (Р318): изтрит клас не бива тихо да остави продуктите без
        // надбавка, нито да ги изтрие. Използван клас се отказва
        // (`shipping_class.in_use`), а базата е последната преграда, ако продукт
        // го вземе между проверката и триенето.
        builder.HasOne(variant => variant.ShippingClass)
            .WithMany()
            .HasForeignKey(variant => variant.ShippingClassId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
