using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pero.Domain.Catalog;

namespace Pero.Infrastructure.Persistence.Configurations;

public class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    /// <summary>Последователността, от която идва `Product.Number` (Р177).</summary>
    public const string NumberSequence = "ProductNumbers";

    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.ToTable("Products");

        builder.HasKey(produkt => produkt.Id);

        builder.Property(produkt => produkt.Number)
            .HasDefaultValueSql($"NEXT VALUE FOR [{NumberSequence}]");

        builder.HasIndex(produkt => produkt.Number).IsUnique();

        builder.Property(produkt => produkt.Name).HasMaxLength(300).IsRequired();
        builder.Property(produkt => produkt.Slug).HasMaxLength(300).IsRequired();

        // HTML-ът е без таван, защото таванът е върху видимия текст до него (Р198).
        builder.Property(produkt => produkt.ShortDescription).IsRequired();
        builder.Property(produkt => produkt.ShortDescriptionText)
            .HasMaxLength(Product.ShortDescriptionMaxLength)
            .IsRequired();

        builder.Property(produkt => produkt.Description).IsRequired();
        builder.Property(produkt => produkt.MetaTitle).HasMaxLength(200);
        builder.Property(produkt => produkt.MetaDescription).HasMaxLength(400);

        builder.Property(produkt => produkt.Kind)
            .HasConversion<string>()
            .HasMaxLength(24)
            .IsRequired();

        builder.Property(produkt => produkt.Status)
            .HasConversion<string>()
            .HasMaxLength(16)
            .IsRequired();

        builder.Property(produkt => produkt.ManufacturerName).HasMaxLength(300).IsRequired();
        builder.Property(produkt => produkt.ManufacturerAddress).HasMaxLength(300).IsRequired();
        builder.Property(produkt => produkt.EuResponsibleName).HasMaxLength(300);
        builder.Property(produkt => produkt.EuResponsibleAddress).HasMaxLength(300);
        builder.Property(produkt => produkt.SafetyWarnings).HasMaxLength(2000);

        builder.Property(produkt => produkt.EngravingPrice).HasPrecision(18, 2);

        // Адресът е публичен (`/produkt/<slug>`) и уникален в целия магазин —
        // ограничение в базата, не само проверка в услугата (Р26).
        builder.HasIndex(produkt => produkt.Slug).IsUnique();

        // Трите заявки, които витрината прави най-често: продуктите в
        // категория, продуктите на марка и „какво е публикувано“.
        builder.HasIndex(produkt => new { produkt.CategoryId, produkt.Status, produkt.SortOrder });
        builder.HasIndex(produkt => new { produkt.BrandId, produkt.Status });
        builder.HasIndex(produkt => produkt.Status);

        // Витрината винаги филтрира по състояние и подрежда по дата на
        // публикуване: „Най-нови“ е подредба по подразбиране в три от
        // четирите страници на каталога.
        builder.HasIndex(produkt => new { produkt.Status, produkt.PublishedAt });

        // `Restrict` и за трите: категория, марка или серия с продукти не се
        // трие. Това е Р24, продължено — и затваря `category.has_products`,
        // `brand.has_products` и `series.has_products`. Услугата отказва с
        // 409 преди базата; чуждият ключ е предпазителят, ако някой ден
        // някой забрави проверката.
        builder.HasOne(produkt => produkt.Category)
            .WithMany()
            .HasForeignKey(produkt => produkt.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(produkt => produkt.Brand)
            .WithMany()
            .HasForeignKey(produkt => produkt.BrandId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(produkt => produkt.ProductSeries)
            .WithMany()
            .HasForeignKey(produkt => produkt.ProductSeriesId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
