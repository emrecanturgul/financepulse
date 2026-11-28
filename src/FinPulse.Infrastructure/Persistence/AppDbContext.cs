using FinPulse.Application.Abstractions;
using FinPulse.Application.Exceptions;
using FinPulse.Domain.Entities;
using FinPulse.Domain.Enums;
using FinPulse.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Npgsql;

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
    public DbSet<PlannedCashFlow> PlannedCashFlows => Set<PlannedCashFlow>();
    public DbSet<Budget> Budgets => Set<Budget>();
    public DbSet<Counterparty> Counterparties => Set<Counterparty>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<CpiIndexValue> CpiIndexValues => Set<CpiIndexValue>();

    // Check-then-insert in the handlers gives a friendly 409 in the normal case; this catches the race where two
    // requests pass the check at the same moment and the unique index rejects the second one (otherwise a 500).
    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        try
        {
            return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } unique)
        {
            throw new ConflictException(unique.ConstraintName == "IX_Users_Email"
                ? "Bu e-posta adresiyle kayıtlı bir kullanıcı var."
                : "Bu kayıt zaten mevcut.");
        }
    }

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
        configurationBuilder.Properties<RecurrenceFrequency>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<CounterpartyKind>().HaveConversion<string>().HaveMaxLength(20);

        // Default for money amounts; rates and TRY snapshots override this in their configurations.
        configurationBuilder.Properties<decimal>().HavePrecision(18, 4);
    }
}
