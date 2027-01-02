using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pero.Domain.Catalog;

namespace Pero.Infrastructure.Persistence.Configurations;

public class BrandFaqConfiguration : IEntityTypeConfiguration<BrandFaq>
{
    public void Configure(EntityTypeBuilder<BrandFaq> builder)
    {
        builder.ToTable("BrandFaqs");

        builder.HasKey(red => red.Id);

        builder.Property(red => red.Question).HasMaxLength(300).IsRequired();

        // 4000 е таванът на nvarchar преди LOB — отговорът е абзац-два, не
        // статия, а под тавана колоната остава сравнима и индексируема.
        builder.Property(red => red.Answer).HasMaxLength(4000).IsRequired();

        // Списъкът се чете винаги цял, по марка и в ред — един индекс
        // покрива и двете.
        builder.HasIndex(red => new { red.BrandId, red.SortOrder });

        // Cascade, за разлика от сериите и продуктите (Restrict): редовете са
        // принадлежност на марката, както ЧЗВ на категорията — изтриването ѝ
        // няма какво да пази от тях.
        builder.HasOne(red => red.Brand)
            .WithMany()
            .HasForeignKey(red => red.BrandId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
