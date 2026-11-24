using FinPulse.Application.Abstractions;
using FinPulse.Domain.Entities;
using FinPulse.Domain.Enums;
using FinPulse.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace FinPulse.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options), IAppDbContext
{
    public DbSet<Company> Companies => Set<Company>();
    public DbSet<User> Users => Set<User>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Transaction> Transactions => Set<Transaction>();
    public DbSet<FxPosition> FxPositions => Set<FxPosition>();
    public DbSet<ExchangeRate> ExchangeRates => Set<ExchangeRate>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Picks up every IEntityTypeConfiguration in this assembly, so new entities need no edit here.
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // Enums as text: readable in pgAdmin and safe if enum members are ever reordered.
        configurationBuilder.Properties<CurrencyCode>().HaveConversion<string>().HaveMaxLength(3);
        configurationBuilder.Properties<CategoryType>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<UserRole>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<FxPositionKind>().HaveConversion<string>().HaveMaxLength(20);

        // Default for money amounts; rates and TRY snapshots override this in their configurations.
        configurationBuilder.Properties<decimal>().HavePrecision(18, 4);
    }
}
