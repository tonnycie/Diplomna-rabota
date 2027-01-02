using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pero.Domain.Blog;

namespace Pero.Infrastructure.Persistence.Configurations;

/// <summary>
/// Публикациите (задача „Блог“, 1.2). Към `MediaAssets` няма чужд ключ, както
/// навсякъде в проекта: снимката я пази `MediaUsageLookup`.
/// </summary>
public class BlogPostConfiguration : IEntityTypeConfiguration<BlogPost>
{
    public void Configure(EntityTypeBuilder<BlogPost> builder)
    {
        builder.ToTable("BlogPosts");

        builder.HasKey(publikaciya => publikaciya.Id);

        builder.Property(publikaciya => publikaciya.Title).HasMaxLength(BlogLimits.TitleMax).IsRequired();
        builder.Property(publikaciya => publikaciya.Slug).HasMaxLength(BlogLimits.SlugMax).IsRequired();
        builder.Property(publikaciya => publikaciya.ContentHtml).IsRequired();

        builder.Property(publikaciya => publikaciya.Status)
            .HasConversion<string>()
            .HasMaxLength(16)
            .IsRequired();

        // Подразбирането е за редовете отпреди M0038, както `StockStatus` в M0021:
        // с празен низ старата статия не би се прочела като шаблон.
        builder.Property(publikaciya => publikaciya.Template)
            .HasConversion<string>()
            .HasMaxLength(16)
            .IsRequired()
            .HasDefaultValue(BlogTemplate.Standard);

        // Уникалността е в базата (Р26): два едновременни записа с един адрес
        // минават проверката и двата, а индексът пуска само първия.
        builder.HasIndex(publikaciya => publikaciya.Slug).IsUnique();

        // Списъкът в магазина: публикуваните, най-новите отгоре.
        builder.HasIndex(publikaciya => new { publikaciya.Status, publikaciya.PublishedAt });

        // Фоновата задача: насрочените, чийто час е дошъл.
        builder.HasIndex(publikaciya => new { publikaciya.Status, publikaciya.ScheduledFor });

        builder.HasIndex(publikaciya => publikaciya.FeaturedImageMediaAssetId);

        // `Restrict`: потребител с публикации не се трие (решение 10). Услугата
        // отказва с 409 по-рано; ключът е предпазителят.
        builder.HasOne(publikaciya => publikaciya.Author)
            .WithMany()
            .HasForeignKey(publikaciya => publikaciya.AuthorId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class BlogCategoryConfiguration : IEntityTypeConfiguration<BlogCategory>
{
    public void Configure(EntityTypeBuilder<BlogCategory> builder)
    {
        builder.ToTable("BlogCategories");

        builder.HasKey(kategoriya => kategoriya.Id);

        builder.Property(kategoriya => kategoriya.Name).HasMaxLength(BlogLimits.TermNameMax).IsRequired();
        builder.Property(kategoriya => kategoriya.Slug).HasMaxLength(BlogLimits.SlugMax).IsRequired();
        builder.Property(kategoriya => kategoriya.Description).HasMaxLength(BlogLimits.TermDescriptionMax);

        builder.HasIndex(kategoriya => kategoriya.Slug).IsUnique();

        // `Restrict`: изтриването качва децата едно ниво (решение 11) в услугата,
        // в същата транзакция. Каскада би изтрила поддървото.
        builder.HasOne(kategoriya => kategoriya.Parent)
            .WithMany()
            .HasForeignKey(kategoriya => kategoriya.ParentId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class BlogTagConfiguration : IEntityTypeConfiguration<BlogTag>
{
    public void Configure(EntityTypeBuilder<BlogTag> builder)
    {
        builder.ToTable("BlogTags");

        builder.HasKey(etiket => etiket.Id);

        builder.Property(etiket => etiket.Name).HasMaxLength(BlogLimits.TermNameMax).IsRequired();
        builder.Property(etiket => etiket.Slug).HasMaxLength(BlogLimits.SlugMax).IsRequired();
        builder.Property(etiket => etiket.Description).HasMaxLength(BlogLimits.TermDescriptionMax);

        builder.HasIndex(etiket => etiket.Slug).IsUnique();
    }
}

/// <summary>
/// Връзките публикация–термин: `Cascade` от двете страни. Изтриването на
/// термин винаги минава и само разкача (решение 11).
/// </summary>
public class BlogPostCategoryConfiguration : IEntityTypeConfiguration<BlogPostCategory>
{
    public void Configure(EntityTypeBuilder<BlogPostCategory> builder)
    {
        builder.ToTable("BlogPostCategories");

        builder.HasKey(vrazka => new { vrazka.BlogPostId, vrazka.BlogCategoryId });

        builder.HasIndex(vrazka => vrazka.BlogCategoryId);

        builder.HasOne(vrazka => vrazka.BlogPost)
            .WithMany(publikaciya => publikaciya.Categories)
            .HasForeignKey(vrazka => vrazka.BlogPostId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(vrazka => vrazka.BlogCategory)
            .WithMany()
            .HasForeignKey(vrazka => vrazka.BlogCategoryId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class BlogPostTagConfiguration : IEntityTypeConfiguration<BlogPostTag>
{
    public void Configure(EntityTypeBuilder<BlogPostTag> builder)
    {
        builder.ToTable("BlogPostTags");

        builder.HasKey(vrazka => new { vrazka.BlogPostId, vrazka.BlogTagId });

        builder.HasIndex(vrazka => vrazka.BlogTagId);

        builder.HasOne(vrazka => vrazka.BlogPost)
            .WithMany(publikaciya => publikaciya.Tags)
            .HasForeignKey(vrazka => vrazka.BlogPostId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(vrazka => vrazka.BlogTag)
            .WithMany()
            .HasForeignKey(vrazka => vrazka.BlogTagId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class BlogCommentConfiguration : IEntityTypeConfiguration<BlogComment>
{
    public void Configure(EntityTypeBuilder<BlogComment> builder)
    {
        builder.ToTable("BlogComments");

        builder.HasKey(komentar => komentar.Id);

        builder.Property(komentar => komentar.AuthorName).HasMaxLength(BlogLimits.CommentNameMax).IsRequired();
        builder.Property(komentar => komentar.Body).HasMaxLength(BlogLimits.CommentMax).IsRequired();

        builder.Property(komentar => komentar.Status)
            .HasConversion<string>()
            .HasMaxLength(16)
            .IsRequired();

        // Коментарите под статия, по състояние и време — магазинът и панелът.
        builder.HasIndex(komentar => new { komentar.BlogPostId, komentar.Status, komentar.CreatedAt });

        // Броят на чакащите в менюто и табовете в „Коментари“.
        builder.HasIndex(komentar => komentar.Status);

        builder.HasOne(komentar => komentar.BlogPost)
            .WithMany(publikaciya => publikaciya.Comments)
            .HasForeignKey(komentar => komentar.BlogPostId)
            .OnDelete(DeleteBehavior.Cascade);

        // Без каскада: SQL Server не пуска два пътя на изтриване до една таблица
        // (от публикацията направо и през горния коментар). Отговорите падат
        // заедно с горния в услугата, а с публикацията — по първия път.
        builder.HasOne(komentar => komentar.Parent)
            .WithMany()
            .HasForeignKey(komentar => komentar.ParentId)
            .OnDelete(DeleteBehavior.NoAction);

        // Изтрит профил: коментарът остава, подписан „Изтрит потребител“.
        builder.HasOne<Pero.Domain.Identity.AppUser>()
            .WithMany()
            .HasForeignKey(komentar => komentar.UserId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
