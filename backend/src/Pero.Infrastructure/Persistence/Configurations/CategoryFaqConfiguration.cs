using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pero.Domain.Catalog;

namespace Pero.Infrastructure.Persistence.Configurations;

public class CategoryFaqConfiguration : IEntityTypeConfiguration<CategoryFaq>
{
    public void Configure(EntityTypeBuilder<CategoryFaq> builder)
    {
        builder.ToTable("CategoryFaqs");

        builder.HasKey(red => red.Id);

        builder.Property(red => red.Question).HasMaxLength(300).IsRequired();

        // 4000 е таванът на nvarchar преди LOB — отговорът е абзац-два, не
        // статия, а под тавана колоната остава сравнима и индексируема.
        builder.Property(red => red.Answer).HasMaxLength(4000).IsRequired();

        // Списъкът се чете винаги цял, по категория и в ред — един индекс
        // покрива и двете.
        builder.HasIndex(red => new { red.CategoryId, red.SortOrder });

        // Cascade, за разлика от децата и продуктите (Restrict): редовете са
        // принадлежност на категорията, като връзките ѝ с атрибутите —
        // изтриването ѝ няма какво да пази от тях.
        builder.HasOne(red => red.Category)
            .WithMany()
            .HasForeignKey(red => red.CategoryId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
