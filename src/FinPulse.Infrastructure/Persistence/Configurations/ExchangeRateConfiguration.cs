using FinPulse.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinPulse.Infrastructure.Persistence.Configurations;

internal sealed class ExchangeRateConfiguration : IEntityTypeConfiguration<ExchangeRate>
{
    public void Configure(EntityTypeBuilder<ExchangeRate> builder)
    {
        builder.HasKey(x => x.Id);
        // Database identity column, unlike the Guid entities.
        builder.Property(x => x.Id).UseIdentityByDefaultColumn();

        // TCMB publishes 4 decimals; 6 leaves room for cross rates.
        builder.Property(x => x.BuyingRate).HasPrecision(18, 6);
        builder.Property(x => x.SellingRate).HasPrecision(18, 6);
        builder.Property(x => x.Source).HasMaxLength(50).IsRequired();

        // One rate per currency per day; the import job (task 43) relies on this to stay idempotent.
        builder.HasIndex(x => new { x.Currency, x.Date }).IsUnique();
    }
}
