using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pero.Domain.Catalog;

namespace Pero.Infrastructure.Persistence.Configurations;

public class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    public void Configure(EntityTypeBuilder<Category> builder)
    {
        builder.ToTable("Categories");

        builder.HasKey(kategoriya => kategoriya.Id);

        builder.Property(kategoriya => kategoriya.Name).HasMaxLength(200).IsRequired();
        builder.Property(kategoriya => kategoriya.Slug).HasMaxLength(200).IsRequired();

        // 450 е таванът за индексирана колона в SQL Server при nvarchar.
        // Шест нива по 33 знака (ид без тирета плюс черта) са 198 — остава
        // двойно повече, отколкото таванът на дълбочината позволява.
        builder.Property(kategoriya => kategoriya.Path).HasMaxLength(450).IsRequired();

        builder.Property(kategoriya => kategoriya.MetaTitle).HasMaxLength(200);
        builder.Property(kategoriya => kategoriya.MetaDescription).HasMaxLength(400);
        builder.Property(kategoriya => kategoriya.Description);
        builder.Property(kategoriya => kategoriya.BottomDescription);
        builder.Property(kategoriya => kategoriya.FaqTitle).HasMaxLength(200);

        // Ключовете на CatalogSort са до 15 знака; 32 оставя въздух, без да
        // пуска свободен текст в колоната.
        builder.Property(kategoriya => kategoriya.DefaultSort).HasMaxLength(32);

        // Решение Р26: уникалността е в базата, не само в услугата. Две
        // едновременни заявки с един slug минават проверката и двете —
        // същият капан, който в Етап 2 се реши с индекс върху `Sha256`.
        builder.HasIndex(kategoriya => kategoriya.Slug).IsUnique();

        // Индексът върху пътя е причината за целия модел: „всички наследници“
        // е `LIKE '/a/b/%'`, което го ползва отпред назад.
        builder.HasIndex(kategoriya => kategoriya.Path);

        // Дървото се чете по родител и се подрежда ръчно — един индекс
        // покрива и двете.
        builder.HasIndex(kategoriya => new { kategoriya.ParentId, kategoriya.SortOrder });

        builder.HasMany(kategoriya => kategoriya.Children)
            .WithOne(dete => dete.Parent!)
            .HasForeignKey(dete => dete.ParentId)

            // Restrict, не Cascade: каскадата би изтрила цяло поддърво с
            // един DELETE, заедно с продуктите в него. Решение Р24 —
            // категория с деца се отказва с 409.
            .OnDelete(DeleteBehavior.Restrict);

        // Без навигационно свойство към MediaAsset: категорията знае ид-то на
        // снимката си, но не носи самия запис. Иначе всяко четене на дървото
        // би могло да повлече и медията.
        builder.HasIndex(kategoriya => kategoriya.ImageMediaAssetId);

        // Банерът — по същата причина и по същия начин като плочката.
        builder.HasIndex(kategoriya => kategoriya.BannerMediaAssetId);
    }
}
