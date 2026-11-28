using FinPulse.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinPulse.Infrastructure.Persistence.Configurations;

internal sealed class CpiIndexValueConfiguration : IEntityTypeConfiguration<CpiIndexValue>
{
    public void Configure(EntityTypeBuilder<CpiIndexValue> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).UseIdentityByDefaultColumn();

        builder.Property(x => x.SeriesCode).HasMaxLength(60).IsRequired();
        builder.Property(x => x.Value).HasPrecision(18, 4);
        builder.Property(x => x.Source).HasMaxLength(50).IsRequired();

        // One value per series per month; the import relies on this to stay idempotent.
        builder.HasIndex(x => new { x.SeriesCode, x.Month }).IsUnique();
    }
}
