using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pero.Domain.Orders;

namespace Pero.Infrastructure.Persistence.Configurations;

public class ShipmentConfiguration : IEntityTypeConfiguration<Shipment>
{
    public void Configure(EntityTypeBuilder<Shipment> builder)
    {
        builder.ToTable("Shipments");

        builder.Property(pratka => pratka.Direction).HasMaxLength(16).IsRequired();
        builder.Property(pratka => pratka.Status).HasMaxLength(20).IsRequired();
        builder.Property(pratka => pratka.Carrier).HasMaxLength(60);
        builder.Property(pratka => pratka.TrackingNumber).HasMaxLength(64);

        // Ключът е излишен за самата пратка: `Id` стига. Нужен е на документа,
        // който сочи към ДВЕТЕ колони наведнъж и така не може да посочи пратка
        // от чужда поръчка (Р181).
        builder.HasAlternateKey(pratka => new { pratka.Id, pratka.OrderId });

        // Пратките на ЕДНА поръчка, по ред на създаване.
        builder
            .HasIndex(pratka => new { pratka.OrderId, pratka.CreatedAt })
            .HasDatabaseName("IX_Shipments_Order_CreatedAt");

        // `Restrict`, а не каскада: поръчка не се трие (Р156), а каскадата би
        // отнесла и документите, чиито файлове остават на диска без запис.
        //
        // Връзката е еднопосочна. `Order` няма списък с пратки и заявките за
        // поръчки не се променят.
        builder
            .HasOne<Order>()
            .WithMany()
            .HasForeignKey(pratka => pratka.OrderId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
