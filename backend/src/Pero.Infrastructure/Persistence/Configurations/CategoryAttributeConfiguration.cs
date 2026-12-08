using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pero.Domain.Catalog;

namespace Pero.Infrastructure.Persistence.Configurations;

public class CategoryAttributeConfiguration : IEntityTypeConfiguration<CategoryAttribute>
{
    public void Configure(EntityTypeBuilder<CategoryAttribute> builder)
    {
        builder.ToTable("CategoryAttributes");

        // Съставен ключ: една категория закача един атрибут най-много веднъж.
        // Това е и предпазителят срещу дублиране при повторна заявка — не
        // проверка в услугата, а ограничение в базата (същото съображение
        // като Р26).
        builder.HasKey(vrazka => new { vrazka.CategoryId, vrazka.AttributeId });

        builder.HasIndex(vrazka => new { vrazka.CategoryId, vrazka.SortOrder });

        // `Cascade` от двете страни: връзката е само указател. Изтриването на
        // категория или на атрибут маха указателя, без да губи данни — а
        // изтриването на категория вече е отказано, ако има деца.
        builder.HasOne(vrazka => vrazka.Category)
            .WithMany()
            .HasForeignKey(vrazka => vrazka.CategoryId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(vrazka => vrazka.Attribute)
            .WithMany()
            .HasForeignKey(vrazka => vrazka.AttributeId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
