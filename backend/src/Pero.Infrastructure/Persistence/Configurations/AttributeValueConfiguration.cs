using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pero.Domain.Catalog;

namespace Pero.Infrastructure.Persistence.Configurations;

public class AttributeValueConfiguration : IEntityTypeConfiguration<AttributeValue>
{
    public void Configure(EntityTypeBuilder<AttributeValue> builder)
    {
        builder.ToTable("AttributeValues");

        builder.HasKey(stoynost => stoynost.Id);

        builder.Property(stoynost => stoynost.Name).HasMaxLength(200).IsRequired();
        builder.Property(stoynost => stoynost.ShortLabel).HasMaxLength(16);
        builder.Property(stoynost => stoynost.Slug).HasMaxLength(200).IsRequired();

        // `#RRGGBB` — седем знака с решетката.
        builder.Property(stoynost => stoynost.SwatchHex).HasMaxLength(7).IsFixedLength();
        builder.Property(stoynost => stoynost.SwatchHex2).HasMaxLength(7).IsFixedLength();

        builder.Property(stoynost => stoynost.Description)
            .HasMaxLength(AttributeValue.DescriptionMaxLength);

        // Уникален в рамките на атрибута, като серията в марката: „черен“
        // може да е стойност и на „цвят на корпуса“, и на „цвят на мастилото“.
        builder.HasIndex(stoynost => new { stoynost.AttributeId, stoynost.Slug }).IsUnique();

        builder.HasIndex(stoynost => new { stoynost.AttributeId, stoynost.SortOrder });

        builder.HasIndex(stoynost => stoynost.SwatchMediaAssetId);

        // `Cascade` — и тук различно от Р24, но по обратната причина:
        // стойност без атрибут е безсмислена, не просто непривързана.
        // Шестте дебелини на перото не значат нищо без „дебелина на перото“.
        // Изтриването на атрибут с продукти ще се отказва с 409 в Етап 5;
        // дотогава то е съзнателно действие и екранът казва колко стойности
        // ще отидат с него.
        builder.HasOne(stoynost => stoynost.Attribute)
            .WithMany(atribut => atribut.Values)
            .HasForeignKey(stoynost => stoynost.AttributeId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
