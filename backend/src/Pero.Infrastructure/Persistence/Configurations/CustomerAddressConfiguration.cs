using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pero.Domain.Customers;

namespace Pero.Infrastructure.Persistence.Configurations;

public class CustomerAddressConfiguration : IEntityTypeConfiguration<CustomerAddress>
{
    public void Configure(EntityTypeBuilder<CustomerAddress> builder)
    {
        builder.ToTable("CustomerAddresses");

        builder.Property(adres => adres.Label).HasMaxLength(60).IsRequired();
        builder.Property(adres => adres.RecipientName).HasMaxLength(200).IsRequired();
        builder.Property(adres => adres.Phone).HasMaxLength(30).IsRequired();
        builder.Property(adres => adres.Country).HasMaxLength(60).IsRequired();
        builder.Property(adres => adres.City).HasMaxLength(120).IsRequired();
        builder.Property(adres => adres.PostalCode).HasMaxLength(20).IsRequired();
        builder.Property(adres => adres.Line1).HasMaxLength(300).IsRequired();
        builder.Property(adres => adres.Line2).HasMaxLength(300);

        builder.Property(adres => adres.CompanyName).HasMaxLength(200);
        builder.Property(adres => adres.CompanyRegistrationNumber).HasMaxLength(20);
        builder.Property(adres => adres.CompanyVatNumber).HasMaxLength(20);
        builder.Property(adres => adres.CompanyResponsiblePerson).HasMaxLength(200);

        // Адресната книга се чете цялата, подредена, при всяко отваряне на
        // профила и на плащането.
        builder.HasIndex(adres => new { adres.UserId, adres.SortOrder });

        // Изтрит профил отнася адресите си: те нямат смисъл без него, а
        // поръчката пази адреса като СТОЙНОСТИ, не като връзка — затова
        // каскадата не може да повреди стара поръчка.
        builder.HasOne(adres => adres.User)
            .WithMany()
            .HasForeignKey(adres => adres.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
