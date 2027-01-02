using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pero.Domain.Shipping;

namespace Pero.Infrastructure.Persistence.Configurations;

public class ShippingMethodConfiguration : IEntityTypeConfiguration<ShippingMethod>
{
    public void Configure(EntityTypeBuilder<ShippingMethod> builder)
    {
        builder.ToTable("ShippingMethods", tablica =>
            tablica.HasCheckConstraint(
                "CK_ShippingMethods_CourierCost",
                "[CourierCost] IS NULL OR ([CourierCost] >= 0 AND [CourierCost] <= 999.99)"));

        builder.Property(metod => metod.Code).HasMaxLength(40).IsRequired();
        builder.Property(metod => metod.Name).HasMaxLength(120).IsRequired();
        builder.Property(metod => metod.Description).HasMaxLength(300);
        builder.Property(metod => metod.Carrier).HasMaxLength(60);

        builder.Property(metod => metod.Price).HasPrecision(18, 2);
        builder.Property(metod => metod.FreeOver).HasPrecision(18, 2);
        builder.Property(metod => metod.CourierCost).HasPrecision(18, 2);

        // Кодът е онова, по което правилата познават метода — значи два реда
        // с един код биха направили `PaymentCompatibility` недетерминирана.
        builder.HasIndex(metod => metod.Code).IsUnique();

        builder.HasIndex(metod => new { metod.IsActive, metod.SortOrder });
    }
}

public class ShippingClassConfiguration : IEntityTypeConfiguration<ShippingClass>
{
    public void Configure(EntityTypeBuilder<ShippingClass> builder)
    {
        builder.ToTable("ShippingClasses", tablica =>
            tablica.HasCheckConstraint(
                "CK_ShippingClasses_Surcharge",
                "[Surcharge] >= 0 AND [Surcharge] <= 999.99"));

        builder.Property(klas => klas.Name).HasMaxLength(ShippingClassLimits.ImeMaks).IsRequired();
        builder.Property(klas => klas.Description).HasMaxLength(ShippingClassLimits.OpisanieMaks);
        builder.Property(klas => klas.Surcharge).HasPrecision(18, 2);

        // Името е онова, което клиентът чете („вкл. 1,50 € за „Чупливо““): два
        // класа с едно име биха изглеждали като един с две цени.
        builder.HasIndex(klas => klas.Name).IsUnique();
    }
}

public class PaymentMethodConfiguration : IEntityTypeConfiguration<PaymentMethod>
{
    public void Configure(EntityTypeBuilder<PaymentMethod> builder)
    {
        builder.ToTable("PaymentMethods");

        builder.Property(metod => metod.Code).HasMaxLength(40).IsRequired();
        builder.Property(metod => metod.Name).HasMaxLength(120).IsRequired();
        builder.Property(metod => metod.Description).HasMaxLength(300);
        builder.Property(metod => metod.Surcharge).HasPrecision(18, 2);

        builder.HasIndex(metod => metod.Code).IsUnique();
        builder.HasIndex(metod => new { metod.IsActive, metod.SortOrder });
    }
}

public class CourierOfficeConfiguration : IEntityTypeConfiguration<CourierOffice>
{
    public void Configure(EntityTypeBuilder<CourierOffice> builder)
    {
        builder.ToTable("CourierOffices");

        builder.Property(ofis => ofis.Carrier).HasMaxLength(60).IsRequired();
        builder.Property(ofis => ofis.ExternalId).HasMaxLength(60);
        builder.Property(ofis => ofis.Name).HasMaxLength(160).IsRequired();
        builder.Property(ofis => ofis.City).HasMaxLength(120).IsRequired();
        builder.Property(ofis => ofis.Address).HasMaxLength(300).IsRequired();
        builder.Property(ofis => ofis.OpeningHours).HasMaxLength(160).IsRequired();

        // Търсенето е по ГРАД: това е единствената заявка, която екранът прави.
        builder.HasIndex(ofis => new { ofis.City, ofis.Carrier });

        // Синхронизацията ще търси по идентификатора на куриера, за да обнови
        // реда вместо да го дублира. Филтриран, защото собствените офиси нямат
        // външен идентификатор — а филтър няма да има, ако не се сложи сега:
        // уникален индекс върху nullable колона EF Core филтрира сам, и там
        // филтърът е верен (вж. бележката в `CartItemConfiguration`).
        builder.HasIndex(ofis => new { ofis.Carrier, ofis.ExternalId })
            .IsUnique()
            .HasFilter("[ExternalId] IS NOT NULL");
    }
}
