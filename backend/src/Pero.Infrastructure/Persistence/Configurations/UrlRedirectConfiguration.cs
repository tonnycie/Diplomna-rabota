using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pero.Domain.Seo;

namespace Pero.Infrastructure.Persistence.Configurations;

public class UrlRedirectConfiguration : IEntityTypeConfiguration<UrlRedirect>
{
    public void Configure(EntityTypeBuilder<UrlRedirect> builder)
    {
        builder.ToTable("UrlRedirects");

        builder.HasKey(red => red.Id);

        builder.Property(red => red.FromPath).HasMaxLength(450).IsRequired();
        builder.Property(red => red.ToPath).HasMaxLength(450).IsRequired();
        builder.Property(red => red.Reason).HasMaxLength(64).IsRequired();

        // Уникален: един адрес не може да сочи на две места. Освен това
        // всяка заявка, която удари 404, ще пита тази таблица — индексът е
        // причината въпросът да е евтин.
        builder.HasIndex(red => red.FromPath).IsUnique();

        // Свиването на верига търси по ToPath: „кой сочи към адреса, който
        // сега се мести“.
        builder.HasIndex(red => red.ToPath);
    }
}
