using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pero.Domain.Media;

namespace Pero.Infrastructure.Persistence.Configurations;

public class MediaAssetConfiguration : IEntityTypeConfiguration<MediaAsset>
{
    public void Configure(EntityTypeBuilder<MediaAsset> builder)
    {
        builder.ToTable("MediaAssets");

        builder.HasKey(zapis => zapis.Id);

        // Като низ, не като число: ERD-то в дипломната работа трябва да се
        // чете без таблица за превод, а `Kind = 2` не казва нищо.
        builder.Property(zapis => zapis.Kind)
            .HasConversion<string>()
            .HasMaxLength(16)
            .IsRequired();

        builder.Property(zapis => zapis.OriginalFileName).HasMaxLength(256).IsRequired();
        builder.Property(zapis => zapis.StoredPath).HasMaxLength(512).IsRequired();
        builder.Property(zapis => zapis.ContentType).HasMaxLength(128).IsRequired();

        // 64 шестнайсетични знака — точно колкото е SHA-256.
        builder.Property(zapis => zapis.Sha256).HasMaxLength(64).IsRequired().IsFixedLength();

        builder.Property(zapis => zapis.AltText).HasMaxLength(512);
        builder.Property(zapis => zapis.Title).HasMaxLength(256);
        builder.Property(zapis => zapis.ShortDescription).HasMaxLength(512);

        // Дългото описание е без таван: това е мястото за текста, който върви
        // с илюстрацията в блога.
        builder.Property(zapis => zapis.LongDescription);

        // Решение Р16: качването на вече качен файл не прави второ копие.
        // Уникалността е в базата, не само в кода — две паралелни качвания на
        // същия файл иначе минават и двете проверки, преди да запишат.
        builder.HasIndex(zapis => zapis.Sha256).IsUnique();

        // Библиотеката се отваря на „последното качено отгоре“.
        builder.HasIndex(zapis => zapis.CreatedAt).IsDescending();

        builder.HasIndex(zapis => zapis.Kind);

        builder.HasMany(zapis => zapis.Renditions)
            .WithOne(versiya => versiya.Asset!)
            .HasForeignKey(versiya => versiya.MediaAssetId)

            // Каскада тук е правилната: версията без оригинала си е файл,
            // който никой не може да намери и никой няма да изтрие.
            .OnDelete(DeleteBehavior.Cascade);
    }
}
