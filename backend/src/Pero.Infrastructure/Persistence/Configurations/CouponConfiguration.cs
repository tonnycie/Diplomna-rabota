using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pero.Domain.Orders;

namespace Pero.Infrastructure.Persistence.Configurations;

public class CouponConfiguration : IEntityTypeConfiguration<Coupon>
{
    public void Configure(EntityTypeBuilder<Coupon> builder)
    {
        builder.ToTable("Coupons");

        builder.Property(kupon => kupon.Code).HasMaxLength(40).IsRequired();
        builder.Property(kupon => kupon.Name).HasMaxLength(160);
        builder.Property(kupon => kupon.Kind).HasMaxLength(20).IsRequired();
        builder.Property(kupon => kupon.Scope).HasMaxLength(20).IsRequired();

        builder.Property(kupon => kupon.Value).HasPrecision(18, 4);
        builder.Property(kupon => kupon.MinimumSubtotal).HasPrecision(18, 2);

        // Кодът се пази с ГЛАВНИ букви и се сравнява така: клиентът го
        // преписва от имейл или го чува по телефона. Уникалният индекс пази от
        // два купона с един код — иначе „кой от двата“ решава подредбата на
        // заявката, тоест нищо.
        builder.HasIndex(kupon => kupon.Code).IsUnique();

        builder.HasIndex(kupon => new { kupon.IsActive, kupon.ValidTo });
    }
}

public class CouponRedemptionConfiguration : IEntityTypeConfiguration<CouponRedemption>
{
    public void Configure(EntityTypeBuilder<CouponRedemption> builder)
    {
        builder.ToTable("CouponRedemptions");

        builder.Property(red => red.Email).HasMaxLength(256).IsRequired();
        builder.Property(red => red.Amount).HasPrecision(18, 2);

        // Броячът „колко пъти общо“ се чете по този индекс.
        builder.HasIndex(red => red.CouponId);

        // Таванът НА КЛИЕНТ се чете по имейл, не по `UserId`: гостът няма
        // профил, а същият човек поръчва ту като гост, ту влязъл.
        builder.HasIndex(red => new { red.CouponId, red.Email });

        builder.HasIndex(red => red.OrderId);

        // Купонът не се изтрива, докато има употреби: употребата е ред в
        // счетоводството на кампанията, не украшение. `Restrict`, не
        // `Cascade` — изтрит купон не бива да заличи следата от отстъпките,
        // които вече са дадени.
        builder.HasOne<Coupon>()
            .WithMany()
            .HasForeignKey(red => red.CouponId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Order>()
            .WithMany()
            .HasForeignKey(red => red.OrderId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
