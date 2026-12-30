using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pero.Domain.Catalog;

namespace Pero.Infrastructure.Persistence.Configurations;

public class BrandConfiguration : IEntityTypeConfiguration<Brand>
{
    public void Configure(EntityTypeBuilder<Brand> builder)
    {
        builder.ToTable("Brands");

        builder.HasKey(marka => marka.Id);

        builder.Property(marka => marka.Name).HasMaxLength(200).IsRequired();
        builder.Property(marka => marka.Slug).HasMaxLength(200).IsRequired();
        builder.Property(marka => marka.MetaTitle).HasMaxLength(200);
        builder.Property(marka => marka.MetaDescription).HasMaxLength(400);
        builder.Property(marka => marka.Description);
        builder.Property(marka => marka.BottomDescription);
        builder.Property(marka => marka.FaqTitle).HasMaxLength(200);

        builder.HasIndex(marka => marka.Slug).IsUnique();
        builder.HasIndex(marka => marka.SortOrder);

        // Подмарките се четат по родителя (таблицата и броячът по поддърво).
        builder.HasIndex(marka => marka.ParentId);

        // Банерът — като при категориите: връзка към библиотеката без чужд
        // ключ, услугата пази витрината от висящо ид.
        builder.HasIndex(marka => marka.BannerMediaAssetId);

        // Restrict, не Cascade: подмарките блокират изтриването на родителя
        // (правилото на панела), а cascade върху самореференция SQL Server
        // и бездруго отказва. Без навигации — никой не чете дърво от марки.
        builder.HasOne<Brand>()
            .WithMany()
            .HasForeignKey(marka => marka.ParentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(marka => marka.Series)
            .WithOne(seriya => seriya.Brand!)
            .HasForeignKey(seriya => seriya.BrandId)

            // Restrict: серия без марка е безсмислена, но изтриването на
            // марка с серии трябва да е съзнателно действие, не страничен
            // ефект. Отказва се, както при категориите.
            .OnDelete(DeleteBehavior.Restrict);
    }
}
