using FinPulse.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace FinPulse.Application.Abstractions;

// Handlers query through this instead of AppDbContext, so Application never references Infrastructure.
// DbSet already acts as a repository and SaveChangesAsync as the unit of work (decision 8 in docs/mimari.md).
public interface IAppDbContext
{
    DbSet<Company> Companies { get; }
    DbSet<User> Users { get; }
    DbSet<RefreshToken> RefreshTokens { get; }
    DbSet<Category> Categories { get; }
    DbSet<Transaction> Transactions { get; }
    DbSet<FxPosition> FxPositions { get; }
    DbSet<ExchangeRate> ExchangeRates { get; }
    DbSet<PlannedCashFlow> PlannedCashFlows { get; }
    DbSet<Budget> Budgets { get; }
    DbSet<Counterparty> Counterparties { get; }
    DbSet<Invoice> Invoices { get; }
    DbSet<CpiIndexValue> CpiIndexValues { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
