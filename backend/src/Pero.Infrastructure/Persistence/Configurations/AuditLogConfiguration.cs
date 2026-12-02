using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pero.Domain.Audit;

namespace Pero.Infrastructure.Persistence.Configurations;

public class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.ToTable("AuditLogs");

        builder.HasKey(red => red.Id);

        builder.Property(red => red.UserEmail).HasMaxLength(256).IsRequired();
        builder.Property(red => red.Action).HasMaxLength(64).IsRequired();
        builder.Property(red => red.EntityType).HasMaxLength(64);
        builder.Property(red => red.EntityId).HasMaxLength(64);
        builder.Property(red => red.Ip).HasMaxLength(45);

        // Дневникът се чете почти винаги „последното отгоре“.
        builder.HasIndex(red => red.OccurredAt).IsDescending();

        // „Историята на този запис“ в детайлния изглед на панела.
        builder.HasIndex(red => new { red.EntityType, red.EntityId });

        // „Какво е правил този потребител.“
        builder.HasIndex(red => red.UserId);

        // Нарочно БЕЗ чужд ключ към Users. Редът трябва да преживее
        // изтриването на потребителя — а каскада би го отнесла със себе си и
        // точно следите от изтрития биха изчезнали първи.
    }
}
