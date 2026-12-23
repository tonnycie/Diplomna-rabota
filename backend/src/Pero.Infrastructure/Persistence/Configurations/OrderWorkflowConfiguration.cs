using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pero.Domain.Orders;

namespace Pero.Infrastructure.Persistence.Configurations;

public class OrderStatusChangeConfiguration : IEntityTypeConfiguration<OrderStatusChange>
{
    public void Configure(EntityTypeBuilder<OrderStatusChange> builder)
    {
        builder.ToTable("OrderStatusHistory");

        builder.Property(red => red.FromStatus).HasMaxLength(30).IsRequired();
        builder.Property(red => red.ToStatus).HasMaxLength(30).IsRequired();
        builder.Property(red => red.UserEmail).HasMaxLength(256);
        builder.Property(red => red.Note).HasMaxLength(1000);

        // Разказът на ЕДНА поръчка, по ред на случване. Екранът го чете
        // възходящо (първо приемането), затова индексът е възходящ.
        builder
            .HasIndex(red => new { red.OrderId, red.CreatedAt })
            .HasDatabaseName("IX_OrderStatusHistory_Order_CreatedAt");

        // Каскада, за разлика от книгата на склада: дневникът на състоянията е
        // ЧАСТ от поръчката, не отделен документ. Р156 забранява триенето на
        // поръчка, значи каскадата не се задейства — но ако някой ден се
        // анонимизира (Етап 24), историята трябва да си отиде с нея.
        builder
            .HasOne(red => red.Order)
            .WithMany(porachka => porachka.StatusHistory)
            .HasForeignKey(red => red.OrderId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class OrderNoteConfiguration : IEntityTypeConfiguration<OrderNote>
{
    public void Configure(EntityTypeBuilder<OrderNote> builder)
    {
        builder.ToTable("OrderNotes");

        builder.Property(red => red.Text).HasMaxLength(2000).IsRequired();
        builder.Property(red => red.UserEmail).HasMaxLength(256);

        builder
            .HasIndex(red => new { red.OrderId, red.CreatedAt })
            .HasDatabaseName("IX_OrderNotes_Order_CreatedAt");

        builder
            .HasOne(red => red.Order)
            .WithMany(porachka => porachka.Notes)
            .HasForeignKey(red => red.OrderId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
