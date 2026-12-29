using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pero.Domain.Imports;

namespace Pero.Infrastructure.Persistence.Configurations;

public class ImportRunConfiguration : IEntityTypeConfiguration<ImportRun>
{
    public void Configure(EntityTypeBuilder<ImportRun> builder)
    {
        builder.ToTable("ImportRuns");

        builder.HasKey(run => run.Id);

        builder.Property(run => run.Source)
            .HasConversion<string>()
            .HasMaxLength(24)
            .IsRequired();

        builder.Property(run => run.Status)
            .HasConversion<string>()
            .HasMaxLength(16)
            .IsRequired();

        builder.Property(run => run.FileName)
            .HasMaxLength(ImportRun.FileNameMaxLength)
            .IsRequired();

        builder.Property(run => run.StoredPath)
            .HasMaxLength(260)
            .IsRequired();

        builder.Property(run => run.Currency)
            .HasMaxLength(8)
            .IsRequired();

        builder.Property(run => run.MappingJson).IsRequired();

        // Изгледът „Експорти“ показва последните пускове.
        builder.HasIndex(run => run.CreatedAt);
    }
}

public class ImportRunErrorConfiguration : IEntityTypeConfiguration<ImportRunError>
{
    public void Configure(EntityTypeBuilder<ImportRunError> builder)
    {
        builder.ToTable("ImportRunErrors");

        builder.HasKey(red => red.Id);

        builder.Property(red => red.RawRow)
            .HasMaxLength(ImportRunError.RawRowMaxLength)
            .IsRequired();

        builder.Property(red => red.Message)
            .HasMaxLength(ImportRunError.MessageMaxLength)
            .IsRequired();

        // Каскада: отчетът живее и умира с пуска си (`10-baza-danni.md`).
        builder.HasOne(red => red.ImportRun)
            .WithMany(run => run.ErrorRows)
            .HasForeignKey(red => red.ImportRunId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(red => red.ImportRunId);
    }
}
