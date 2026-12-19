using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pero.Domain.Carts;

namespace Pero.Infrastructure.Persistence.Configurations;

public class CartConfiguration : IEntityTypeConfiguration<Cart>
{
    public void Configure(EntityTypeBuilder<Cart> builder)
    {
        builder.ToTable("Carts");

        // Един клиент, една количка. Филтриран индекс, защото гостите са с
        // null и те са мнозинството: уникалност върху null в SQL Server е
        // уникалност и за гостите, тоест втори гост не би могъл да съществува.
        builder.HasIndex(kolichka => kolichka.UserId)
            .IsUnique()
            .HasFilter("[UserId] IS NOT NULL");

        // Почистването на изтеклите гост-колички чете по това поле.
        builder.HasIndex(kolichka => kolichka.LastActivityAt);

        builder.HasOne(kolichka => kolichka.User)
            .WithMany()
            .HasForeignKey(kolichka => kolichka.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
