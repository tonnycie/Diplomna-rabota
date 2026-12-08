using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pero.Domain.Catalog;

namespace Pero.Infrastructure.Persistence.Configurations;

public class ProductSeriesConfiguration : IEntityTypeConfiguration<ProductSeries>
{
    public void Configure(EntityTypeBuilder<ProductSeries> builder)
    {
        builder.ToTable("ProductSeries");

        builder.HasKey(seriya => seriya.Id);

        builder.Property(seriya => seriya.Name).HasMaxLength(200).IsRequired();
        builder.Property(seriya => seriya.Slug).HasMaxLength(200).IsRequired();
        builder.Property(seriya => seriya.MetaTitle).HasMaxLength(200);
        builder.Property(seriya => seriya.MetaDescription).HasMaxLength(400);
        builder.Property(seriya => seriya.Description);

        // Уникален в рамките на МАРКАТА, не в целия магазин: адресът е
        // `/marka/<марка>/<серия>`, значи две марки могат да имат серия с
        // едно име. „Classic“ е и на Parker, и на Waterman.
        builder.HasIndex(seriya => new { seriya.BrandId, seriya.Slug }).IsUnique();

        builder.HasIndex(seriya => new { seriya.BrandId, seriya.SortOrder });
    }
}
