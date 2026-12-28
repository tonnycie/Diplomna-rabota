using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pero.Domain.Stock;

namespace Pero.Infrastructure.Persistence.Configurations;

public class StockMovementConfiguration : IEntityTypeConfiguration<StockMovement>
{
    public void Configure(EntityTypeBuilder<StockMovement> builder)
    {
        // Доставна цена при корекция би влязла в сметка, в която не ѝ е мястото
        // (Р209), а книгата не се редактира.
        builder.ToTable("StockMovements", tablica => tablica.HasCheckConstraint(
            "CK_StockMovements_DostavkaSamoPriPoluchavane",
            $"[Kind] = '{StockMovementKind.Receipt}' OR ([UnitCost] IS NULL AND [SupplierId] IS NULL)"));

        builder.Property(red => red.Kind).HasMaxLength(20).IsRequired();
        builder.Property(red => red.Reason).HasMaxLength(500);
        builder.Property(red => red.UserEmail).HasMaxLength(256);
        builder.Property(red => red.UnitCost).HasPrecision(18, 2);

        // Историята на ЕДИН вариант, най-новото първо — това е заявката на
        // екрана `/sklad/:variantId` и на диалога с движенията.
        builder
            .HasIndex(red => new { red.ProductVariantId, red.CreatedAt })
            .HasDatabaseName("IX_StockMovements_Variant_CreatedAt");

        // „Какво направи тази поръчка със склада“ — филтриран, защото ръчните
        // движения нямат поръчка и нямат работа в този индекс.
        builder
            .HasIndex(red => red.OrderId)
            .HasFilter("[OrderId] IS NOT NULL")
            .HasDatabaseName("IX_StockMovements_Order");

        // Вариантът е НУЖЕН: движение без вариант не значи нищо. Но
        // изтриването му НЕ трие книгата — `Restrict`. Вариант, който е бил
        // продаван, не се трие, а се спира; каскада тук би изтрила историята
        // на продажбите заедно с него.
        builder
            .HasOne<Domain.Catalog.ProductVariant>()
            .WithMany()
            .HasForeignKey(red => red.ProductVariantId)
            .OnDelete(DeleteBehavior.Restrict);

        // Поръчката НЕ е нужна и връзката ѝ е `SetNull`: изтрита поръчка (а
        // Р156 казва, че такава няма) не бива да изтрие движението — иначе
        // наличността би се разминала с книгата.
        builder
            .HasOne<Domain.Orders.Order>()
            .WithMany()
            .HasForeignKey(red => red.OrderId)
            .OnDelete(DeleteBehavior.SetNull);

        // Доставчик с доставки не се трие: редът в книгата би останал без „от
        // кого“.
        builder
            .HasOne<Supplier>()
            .WithMany()
            .HasForeignKey(red => red.SupplierId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
