using FinPulse.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinPulse.Infrastructure.Persistence.Configurations;

internal sealed class CompanyConfiguration : IEntityTypeConfiguration<Company>
{
    public void Configure(EntityTypeBuilder<Company> builder)
    {
        builder.HasKey(x => x.Id);
        // The domain creates the id; without this EF would treat a set Guid as "already saved".
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        // VKN is 10 digits, TCKN (sole proprietors) is 11.
        builder.Property(x => x.TaxNumber).HasMaxLength(11);

        // TRY amounts rounded to 2 decimals by the domain.
        builder.Property(x => x.OpeningBalance).HasPrecision(18, 2);
        builder.Property(x => x.MinimumCashBuffer).HasPrecision(18, 2);
    }
}
