using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pero.Domain.Catalog;

namespace Pero.Infrastructure.Persistence.Configurations;

public class ProductAttributeConfiguration : IEntityTypeConfiguration<ProductAttribute>
{
    public void Configure(EntityTypeBuilder<ProductAttribute> builder)
    {
        builder.ToTable("Attributes");

        builder.HasKey(atribut => atribut.Id);

        builder.Property(atribut => atribut.Name).HasMaxLength(200).IsRequired();
        builder.Property(atribut => atribut.Slug).HasMaxLength(200).IsRequired();
        builder.Property(atribut => atribut.HelpText).HasMaxLength(512);
        builder.Property(atribut => atribut.Unit).HasMaxLength(16);

        builder.Property(atribut => atribut.InputKind)
            .HasConversion<string>()
            .HasMaxLength(16)
            .IsRequired();

        // Адресът става име на параметър във филтъра, значи е публичен и
        // трябва да е уникален в целия магазин, не в групата.
        builder.HasIndex(atribut => atribut.Slug).IsUnique();

        builder.HasIndex(atribut => new { atribut.AttributeGroupId, atribut.SortOrder });

        // `SetNull`, не `Restrict`. Тук се различава от решение Р24: при
        // категориите детето НЕ МОЖЕ да съществува без родителя, затова
        // изтриването се отказва. Атрибутът обаче живее и без група — null
        // значи „не се показва в спецификациите“ и е законно състояние.
        // Затова изтриването на група оставя атрибутите ѝ без група, вместо
        // да се откаже; екранът го казва предварително.
        builder.HasOne(atribut => atribut.Group)
            .WithMany(grupa => grupa.Attributes)
            .HasForeignKey(atribut => atribut.AttributeGroupId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
