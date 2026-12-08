using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pero.Domain.Catalog;

namespace Pero.Infrastructure.Persistence.Configurations;

public class AttributeGroupConfiguration : IEntityTypeConfiguration<AttributeGroup>
{
    public void Configure(EntityTypeBuilder<AttributeGroup> builder)
    {
        builder.ToTable("AttributeGroups");

        builder.HasKey(grupa => grupa.Id);

        builder.Property(grupa => grupa.Name).HasMaxLength(200).IsRequired();

        builder.HasIndex(grupa => grupa.SortOrder);
    }
}
