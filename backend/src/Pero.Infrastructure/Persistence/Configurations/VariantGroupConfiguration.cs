using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pero.Domain.Catalog;

namespace Pero.Infrastructure.Persistence.Configurations;

public class VariantGroupConfiguration : IEntityTypeConfiguration<VariantGroup>
{
    public void Configure(EntityTypeBuilder<VariantGroup> builder)
    {
        // Групата е само ключ и дати (Р221): име и настройки няма, тя е
        // „тези продукти са един модел“, нищо повече.
        builder.ToTable("VariantGroups");
    }
}

public class VariantGroupMemberConfiguration : IEntityTypeConfiguration<VariantGroupMember>
{
    public void Configure(EntityTypeBuilder<VariantGroupMember> builder)
    {
        builder.ToTable("VariantGroupMembers");

        builder.HasKey(chlen => new { chlen.VariantGroupId, chlen.ProductId });

        // „Един продукт — една група“ го пази БАЗАТА (Р222), не услугата:
        // при две едновременни заявки проверката в услугата минава и на
        // двете, а индексът прави втората грешка, която услугата превежда в
        // учтив отказ — същата философия като `VariantAxisKey`.
        builder.HasIndex(chlen => chlen.ProductId).IsUnique();

        builder.HasOne(chlen => chlen.VariantGroup)
            .WithMany(grupa => grupa.Members)
            .HasForeignKey(chlen => chlen.VariantGroupId)
            .OnDelete(DeleteBehavior.Cascade);

        // Двете каскади минават: по един път към всяка таблица (за разлика
        // от `ProductLinks`, където двете страни сочат към `Products`).
        // Окончателното изтриване на продукт маха членството тук; групата,
        // останала с един член, я разпуска `ProductService.DeleteAsync`.
        builder.HasOne(chlen => chlen.Product)
            .WithMany()
            .HasForeignKey(chlen => chlen.ProductId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
