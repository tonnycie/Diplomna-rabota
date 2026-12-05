using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pero.Domain.Email;

namespace Pero.Infrastructure.Persistence.Configurations;

public class EmailOutboxConfiguration : IEntityTypeConfiguration<OutboxEmail>
{
    public void Configure(EntityTypeBuilder<OutboxEmail> builder)
    {
        builder.ToTable("EmailOutbox");

        builder.HasKey(pismo => pismo.Id);

        builder.Property(pismo => pismo.To).HasMaxLength(256).IsRequired();
        builder.Property(pismo => pismo.Kind).HasMaxLength(64).IsRequired();
        builder.Property(pismo => pismo.Subject).HasMaxLength(256).IsRequired();
        builder.Property(pismo => pismo.HtmlBody).IsRequired();
        builder.Property(pismo => pismo.TextBody).IsRequired();
        builder.Property(pismo => pismo.LastError).HasMaxLength(1024);

        builder.Ignore(pismo => pismo.IsSent);

        // Задачата пита за едно и също всяка минута: „неизпратените, по ред на
        // създаване“. Филтрираният индекс държи в себе си само тях — няколко
        // реда, вместо цялата история на пощата.
        builder.HasIndex(pismo => pismo.CreatedAt)
            .HasDatabaseName("IX_EmailOutbox_Chakashti")
            .HasFilter("[SentAt] IS NULL");

        builder.HasIndex(pismo => pismo.Kind);
    }
}
