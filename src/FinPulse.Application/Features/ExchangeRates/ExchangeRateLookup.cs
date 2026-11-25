using FinPulse.Application.Abstractions;
using FinPulse.Domain.Entities;
using FinPulse.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace FinPulse.Application.Features.ExchangeRates;

// Read-time gap rule: TCMB publishes nothing on weekends and holidays, so a date uses the latest rate on or before it.
// Gaps are never stored as fake rows (domain rule 4).
public sealed class ExchangeRateLookup(IAppDbContext db)
{
    // Null when no rate exists on or before the date (e.g. nothing imported yet).
    public Task<ExchangeRate?> FindOnOrBeforeAsync(CurrencyCode currency, DateOnly date, CancellationToken cancellationToken) =>
        db.ExchangeRates
            .AsNoTracking()
            .Where(rate => rate.Currency == currency && rate.Date <= date)
            .OrderByDescending(rate => rate.Date)
            .FirstOrDefaultAsync(cancellationToken);
}
