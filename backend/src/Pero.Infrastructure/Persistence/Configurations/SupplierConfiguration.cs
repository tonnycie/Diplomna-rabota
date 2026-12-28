using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pero.Domain.Stock;

namespace Pero.Infrastructure.Persistence.Configurations;

public class SupplierConfiguration : IEntityTypeConfiguration<Supplier>
{
    public void Configure(EntityTypeBuilder<Supplier> builder)
    {
        builder.ToTable("Suppliers");

        builder.Property(dostavchik => dostavchik.Name)
            .HasMaxLength(Supplier.NameMaxLength)
            .IsRequired();

        // Уникалността е тук, не в услугата: двама служители може да въведат
        // един и същ нов доставчик едновременно. Сравнението на базата не
        // различава главни и малки букви, значи и „ПЕН ТРЕЙД“ е същият.
        builder.HasIndex(dostavchik => dostavchik.Name).IsUnique();
    }
}
