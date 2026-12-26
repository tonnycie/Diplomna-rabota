using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pero.Domain.Orders;

namespace Pero.Infrastructure.Persistence.Configurations;

public class OrderDocumentConfiguration : IEntityTypeConfiguration<OrderDocument>
{
    public void Configure(EntityTypeBuilder<OrderDocument> builder)
    {
        // Товарителница без пратка няма смисъл: тя е документът НА пратката.
        // Проверката е в базата, не само в кода (Р181), защото кодът, който ще
        // издава товарителници, още не е написан.
        builder.ToTable("OrderDocuments", tablica => tablica.HasCheckConstraint(
            "CK_OrderDocuments_TovaritelnicaSPratka",
            $"[Kind] <> '{OrderDocumentKind.Tovaritelnica}' OR [ShipmentId] IS NOT NULL"));

        builder.Property(dokument => dokument.Kind).HasMaxLength(16).IsRequired();
        builder.Property(dokument => dokument.FileName).HasMaxLength(256).IsRequired();
        builder.Property(dokument => dokument.StoredPath).HasMaxLength(512).IsRequired();
        builder.Property(dokument => dokument.ContentType).HasMaxLength(128).IsRequired();
        builder.Property(dokument => dokument.UserEmail).HasMaxLength(256);

        // Един файл има един запис. Два записа за един файл значат, че
        // изтриването на единия оставя другия да сочи към нищо.
        builder.HasIndex(dokument => dokument.StoredPath).IsUnique();

        // Документите на ЕДНА поръчка, по ред на издаване.
        builder
            .HasIndex(dokument => new { dokument.OrderId, dokument.CreatedAt })
            .HasDatabaseName("IX_OrderDocuments_Order_CreatedAt");

        // И двете връзки са `Restrict`: изтрит запис би оставил файла на диска,
        // без никой да знае чий е.
        builder
            .HasOne<Order>()
            .WithMany()
            .HasForeignKey(dokument => dokument.OrderId)
            .OnDelete(DeleteBehavior.Restrict);

        // Ключът е от ДВЕ колони: документ от поръчка А не може да посочи
        // пратка от поръчка Б. При празен `ShipmentId` SQL Server не проверява
        // връзката, а точно това искаме за фактурата.
        builder
            .HasOne<Shipment>()
            .WithMany()
            .HasForeignKey(dokument => new { dokument.ShipmentId, dokument.OrderId })
            .HasPrincipalKey(pratka => new { pratka.Id, pratka.OrderId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
