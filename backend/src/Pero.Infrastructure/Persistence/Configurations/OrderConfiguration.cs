using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pero.Domain.Orders;

namespace Pero.Infrastructure.Persistence.Configurations;

public class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.ToTable("Orders");

        builder.Property(porachka => porachka.Number).HasMaxLength(32).IsRequired();
        builder.Property(porachka => porachka.Status).HasMaxLength(20).IsRequired();
        builder.Property(porachka => porachka.PaymentState).HasMaxLength(20).IsRequired();

        builder.Property(porachka => porachka.Email).HasMaxLength(256).IsRequired();
        builder.Property(porachka => porachka.Phone).HasMaxLength(40).IsRequired();
        builder.Property(porachka => porachka.CustomerName).HasMaxLength(200).IsRequired();
        builder.Property(porachka => porachka.AccessToken).HasMaxLength(64).IsRequired();

        builder.Property(porachka => porachka.ShippingCode).HasMaxLength(40).IsRequired();
        builder.Property(porachka => porachka.ShippingName).HasMaxLength(160).IsRequired();
        builder.Property(porachka => porachka.Carrier).HasMaxLength(60);
        // 500, не 300: текстът на офиса от картата носи превозвача, името до 160,
        // номера до 20 и адреса до 300 знака (`MapOfficeRules.TekstMaks`, Р316).
        builder.Property(porachka => porachka.OfficeLabel).HasMaxLength(500);
        builder.Property(porachka => porachka.OfficeCode).HasMaxLength(20);
        builder.Property(porachka => porachka.City).HasMaxLength(120);
        builder.Property(porachka => porachka.Street).HasMaxLength(300);
        builder.Property(porachka => porachka.PostalCode).HasMaxLength(20);
        builder.Property(porachka => porachka.Note).HasMaxLength(1000);

        builder.Property(porachka => porachka.PaymentCode).HasMaxLength(40).IsRequired();
        builder.Property(porachka => porachka.PaymentName).HasMaxLength(160).IsRequired();
        builder.Property(porachka => porachka.PaymentReference).HasMaxLength(120);

        builder.Property(porachka => porachka.Subtotal).HasPrecision(18, 2);
        builder.Property(porachka => porachka.Discount).HasPrecision(18, 2);
        builder.Property(porachka => porachka.ShippingCost).HasPrecision(18, 2);

        // Старите поръчки са без клас: нула, не празно — надбавката е сума (Р319).
        builder.Property(porachka => porachka.ShippingSurcharge).HasPrecision(18, 2).HasDefaultValue(0m);
        builder.Property(porachka => porachka.ShippingClassName).HasMaxLength(60);
        builder.Property(porachka => porachka.CourierCost).HasPrecision(18, 2);
        builder.Property(porachka => porachka.Total).HasPrecision(18, 2);
        builder.Property(porachka => porachka.NetAmount).HasPrecision(18, 2);
        builder.Property(porachka => porachka.TaxAmount).HasPrecision(18, 2);
        builder.Property(porachka => porachka.VatRate).HasPrecision(6, 4);

        builder.Property(porachka => porachka.CouponCode).HasMaxLength(40);

        builder.Property(porachka => porachka.CompanyName).HasMaxLength(200);
        builder.Property(porachka => porachka.VatNumber).HasMaxLength(40);
        builder.Property(porachka => porachka.CompanyDetails).HasMaxLength(500);

        // --- Обработка (Етап 13) --------------------------------------------

        builder.Property(porachka => porachka.TrackingNumber).HasMaxLength(64);
        builder.Property(porachka => porachka.CancelReason).HasMaxLength(500);

        // Номерът е онова, което клиентът диктува по телефона: два еднакви
        // номера правят телефонния разговор невъзможен, а не само неудобен.
        builder.HasIndex(porachka => porachka.Number).IsUnique();

        // Токенът на гост се търси заедно с номера (Р141). Уникален индекс,
        // за да не може еднакъв токен да отвори две поръчки.
        builder.HasIndex(porachka => porachka.AccessToken).IsUnique();

        // Индексите по-долу са за Етап 13 и 14 — списъкът, филтрите, отчетите.
        // Слагат се СЕГА, защото индекс, добавен върху пълна таблица, заключва
        // я за времето на създаването си, а дотогава таблицата ще е пълна.
        builder.HasIndex(porachka => porachka.UserId);
        builder.HasIndex(porachka => porachka.Email);
        builder.HasIndex(porachka => new { porachka.Status, porachka.CreatedAt });
        builder.HasIndex(porachka => porachka.CreatedAt);

        // Кошчето (Р232): всяка заявка на списъка пита „в кошчето ли е“, а
        // табът „Кошче“ пита обратното — индексът обслужва и двете.
        builder.HasIndex(porachka => porachka.TrashedAt);

        // Редовете падат с поръчката: ред без поръчка няма смисъл.
        builder.HasMany(porachka => porachka.Items)
            .WithOne(red => red.Order!)
            .HasForeignKey(red => red.OrderId)
            .OnDelete(DeleteBehavior.Cascade);

        // Методите и купонът НЕ падат с изтриването си: поръчката пази имената
        // като стойности (Р122), а връзката е само за отчети. `SetNull`, не
        // `Restrict`: метод, който магазинът вече не ползва, трябва да може да
        // бъде изтрит, без това да заключи сто стари поръчки.
        builder.HasOne<Pero.Domain.Shipping.ShippingMethod>()
            .WithMany()
            .HasForeignKey(porachka => porachka.ShippingMethodId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne<Pero.Domain.Shipping.PaymentMethod>()
            .WithMany()
            .HasForeignKey(porachka => porachka.PaymentMethodId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne<Coupon>()
            .WithMany()
            .HasForeignKey(porachka => porachka.CouponId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

public class OrderItemConfiguration : IEntityTypeConfiguration<OrderItem>
{
    public void Configure(EntityTypeBuilder<OrderItem> builder)
    {
        builder.ToTable("OrderItems");

        builder.Property(red => red.ProductName).HasMaxLength(300).IsRequired();
        builder.Property(red => red.VariantLabel).HasMaxLength(200);
        builder.Property(red => red.Sku).HasMaxLength(64);
        builder.Property(red => red.ProductSlug).HasMaxLength(200);
        builder.Property(red => red.EngravingText).HasMaxLength(120);

        builder.Property(red => red.UnitPrice).HasPrecision(18, 2);
        builder.Property(red => red.LineTotal).HasPrecision(18, 2);
        builder.Property(red => red.EngravingPrice).HasPrecision(18, 2);
        builder.Property(red => red.VatRate).HasPrecision(6, 4);

        // Четири знака, като доставната цена на варианта, от която се преписва (Р327).
        builder.Property(red => red.UnitCost).HasPrecision(18, 4);

        builder.HasIndex(red => red.OrderId);

        // За отчета „кой продукт колко се продава“ (Етап 14).
        builder.HasIndex(red => red.ProductVariantId);

        // Снимката е СТОЙНОСТ в реда (Р122), не връзка към медията: медийният
        // файл може да бъде изтрит, а резюмето на поръчката тогава просто
        // остава без картинка — с име, което е важното. Външен ключ тук би
        // заключил изтриването на снимка заради поръчка отпреди две години.

        // Вариантът НЕ се изтрива заедно с реда и редът не пречи на
        // изтриването му: връзката е само за отчети, а името и цената са
        // преписани в самия ред.
        builder.HasOne<Pero.Domain.Catalog.ProductVariant>()
            .WithMany()
            .HasForeignKey(red => red.ProductVariantId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

public class OrderNumberSequenceConfiguration : IEntityTypeConfiguration<OrderNumberSequence>
{
    public void Configure(EntityTypeBuilder<OrderNumberSequence> builder)
    {
        builder.ToTable("OrderNumberSequences");

        // Годината Е ключът: редът се намира по нея и се създава веднъж на
        // първи януари. Отделно `Id` би значело два реда за една година,
        // всеки със свой брояч.
        builder.HasKey(red => red.Year);

        builder.Property(red => red.Year).ValueGeneratedNever();
    }
}

public class IdempotencyKeyConfiguration : IEntityTypeConfiguration<IdempotencyKey>
{
    public void Configure(EntityTypeBuilder<IdempotencyKey> builder)
    {
        builder.ToTable("IdempotencyKeys");

        builder.Property(red => red.Key).HasMaxLength(100).IsRequired();

        // Уникалността Е механизмът (Р137): втора заявка със същия ключ се
        // спъва в индекса, дори двете да вървят едновременно. Проверка „има ли
        // такъв ключ“ без индекс пропуска точно случая, заради който е писана.
        builder.HasIndex(red => red.Key).IsUnique();

        builder.HasOne<Order>()
            .WithMany()
            .HasForeignKey(red => red.OrderId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
