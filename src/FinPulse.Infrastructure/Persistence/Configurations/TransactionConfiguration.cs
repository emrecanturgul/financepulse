using FinPulse.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinPulse.Infrastructure.Persistence.Configurations;

internal sealed class TransactionConfiguration : IEntityTypeConfiguration<Transaction>
{
    public void Configure(EntityTypeBuilder<Transaction> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        // Money has no identity, so it lives in the same row instead of its own table.
        builder.ComplexProperty(x => x.Amount, money =>
        {
            money.Property(m => m.Amount).HasColumnName("Amount");
            money.Property(m => m.Currency).HasColumnName("Currency");
        });

        // Rounded to 2 decimals by the domain.
        builder.Property(x => x.AmountTry).HasPrecision(18, 2);
        builder.Property(x => x.ExchangeRateUsed).HasPrecision(18, 6);
        builder.Property(x => x.Description).HasMaxLength(500);

        // Reports and the ML daily series always filter by company and date range.
        builder.HasIndex(x => new { x.CompanyId, x.Date });

        builder.HasOne<Company>()
            .WithMany()
            .HasForeignKey(x => x.CompanyId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Category>()
            .WithMany()
            .HasForeignKey(x => x.CategoryId)
            // A category with transactions must not disappear and take history with it.
            .OnDelete(DeleteBehavior.Restrict);
    }
}
