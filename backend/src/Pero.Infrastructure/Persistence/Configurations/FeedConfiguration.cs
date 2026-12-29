using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pero.Domain.Feeds;

namespace Pero.Infrastructure.Persistence.Configurations;

public class FeedConfiguration : IEntityTypeConfiguration<Feed>
{
    public void Configure(EntityTypeBuilder<Feed> builder)
    {
        builder.ToTable("Feeds");

        builder.HasKey(feed => feed.Id);

        builder.Property(feed => feed.Kind)
            .HasConversion<string>()
            .HasMaxLength(24)
            .IsRequired();

        builder.Property(feed => feed.Format)
            .HasConversion<string>()
            .HasMaxLength(8)
            .IsRequired();

        builder.Property(feed => feed.Name)
            .HasMaxLength(Feed.NameMaxLength)
            .IsRequired();

        builder.Property(feed => feed.Token)
            .HasMaxLength(Feed.TokenMaxLength)
            .IsRequired();

        // Публичната точка търси по token — уникален индекс
        // (`10-baza-danni.md`): два фида с един ключ биха си крали файловете.
        builder.HasIndex(feed => feed.Token).IsUnique();

        builder.Property(feed => feed.ColumnsJson).IsRequired();
        builder.Property(feed => feed.FiltersJson).IsRequired();

        builder.Property(feed => feed.FilePath).HasMaxLength(260);
    }
}

public class FeedFetchLogConfiguration : IEntityTypeConfiguration<FeedFetchLog>
{
    public void Configure(EntityTypeBuilder<FeedFetchLog> builder)
    {
        builder.ToTable("FeedFetchLogs");

        builder.HasKey(red => red.Id);

        builder.Property(red => red.UserAgent).HasMaxLength(FeedFetchLog.UserAgentMaxLength);
        builder.Property(red => red.IpAddress).HasMaxLength(FeedFetchLog.IpMaxLength);

        // Каскада: логът живее и умира с фида си (`10-baza-danni.md`).
        builder.HasOne(red => red.Feed)
            .WithMany(feed => feed.FetchLogs)
            .HasForeignKey(red => red.FeedId)
            .OnDelete(DeleteBehavior.Cascade);

        // Панелът пита „кога за последно“ по фид; чистката реже по дата.
        builder.HasIndex(red => new { red.FeedId, red.FetchedAt });
    }
}
