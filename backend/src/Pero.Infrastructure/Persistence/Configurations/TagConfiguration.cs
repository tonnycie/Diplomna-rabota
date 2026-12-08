using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pero.Domain.Catalog;

namespace Pero.Infrastructure.Persistence.Configurations;

public class TagConfiguration : IEntityTypeConfiguration<Tag>
{
    public void Configure(EntityTypeBuilder<Tag> builder)
    {
        builder.ToTable("Tags");

        builder.HasKey(tag => tag.Id);

        // Като низ, по същата причина като `MediaKind` в Етап 2: числото
        // прави дневника нечетим, а вмъкване на стойност в средата на enum-а
        // тихо сменя значението на вече записаните редове.
        builder.Property(tag => tag.Kind)
            .HasConversion<string>()
            .HasMaxLength(16)
            .IsRequired();

        builder.Property(tag => tag.Name).HasMaxLength(200).IsRequired();
        builder.Property(tag => tag.Slug).HasMaxLength(200).IsRequired();
        builder.Property(tag => tag.MetaTitle).HasMaxLength(200);
        builder.Property(tag => tag.MetaDescription).HasMaxLength(400);
        builder.Property(tag => tag.Description);

        // Уникален в рамките на вида: „Коледа“ може да е повод и свободен
        // етикет с различно значение, а адресът носи вида.
        builder.HasIndex(tag => new { tag.Kind, tag.Slug }).IsUnique();

        builder.HasIndex(tag => new { tag.Kind, tag.SortOrder });
    }
}
