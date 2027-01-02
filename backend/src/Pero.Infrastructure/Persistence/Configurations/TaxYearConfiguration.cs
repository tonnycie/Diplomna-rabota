using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pero.Domain.Taxes;

namespace Pero.Infrastructure.Persistence.Configurations;

public class TaxYearConfiguration : IEntityTypeConfiguration<TaxYear>
{
    public void Configure(EntityTypeBuilder<TaxYear> builder)
    {
        builder.ToTable("TaxYears", tablica =>
        {
            tablica.HasCheckConstraint("CK_TaxYears_Year", "[Year] >= 2000 AND [Year] <= 2100");

            // Десетична дроб, не проценти (Р324): „10“ вместо „0.10“ би бил данък
            // от хиляда процента, а 100% е грешка, не ставка.
            tablica.HasCheckConstraint("CK_TaxYears_ProfitRate", "[ProfitRate] >= 0 AND [ProfitRate] < 1");
            tablica.HasCheckConstraint("CK_TaxYears_DividendRate", "[DividendRate] >= 0 AND [DividendRate] < 1");
        });

        // Годината е ключът и я дава човекът, не базата.
        builder.HasKey(godina => godina.Year);
        builder.Property(godina => godina.Year).ValueGeneratedNever();

        builder.Property(godina => godina.LegalForm).HasMaxLength(16).IsRequired();
        builder.Property(godina => godina.ProfitRate).HasPrecision(6, 4);
        builder.Property(godina => godina.DividendRate).HasPrecision(6, 4);
    }
}
