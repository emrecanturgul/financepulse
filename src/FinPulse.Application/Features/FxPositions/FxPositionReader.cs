using FinPulse.Application.Abstractions;
using FinPulse.Application.Abstractions.Authentication;
using FinPulse.Application.Common;
using FinPulse.Application.Features.ExchangeRates;
using FinPulse.Domain.Entities;
using FinPulse.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace FinPulse.Application.Features.FxPositions;

// Loads the caller's positions and the rates they need; valuation itself lives in FxPositionValuation.
public sealed class FxPositionReader(
    IAppDbContext db, ICurrentUser currentUser, ExchangeRateLookup rateLookup, TimeProvider timeProvider)
{
    public async Task<IReadOnlyList<FxPositionResponse>> ListAsync(CancellationToken cancellationToken)
    {
        var (positions, rates) = await LoadAsync(cancellationToken);
        return positions
            .Select(p => FxPositionValuation.Value(p, rates.GetValueOrDefault(p.Amount.Currency)))
            .ToList();
    }

    public async Task<FxPositionSummaryResponse> SummarizeAsync(CancellationToken cancellationToken)
    {
        var (positions, rates) = await LoadAsync(cancellationToken);
        return FxPositionValuation.Summarize(positions, rates);
    }

    public async Task<FxPositionResponse> ValueAsync(FxPosition position, CancellationToken cancellationToken)
    {
        var rate = await rateLookup.FindOnOrBeforeAsync(position.Amount.Currency, Today(), cancellationToken);
        return FxPositionValuation.Value(position, rate);
    }

    private DateOnly Today() => timeProvider.GetTurkeyToday();

    private async Task<(List<FxPosition> Positions, Dictionary<CurrencyCode, ExchangeRate> Rates)> LoadAsync(
        CancellationToken cancellationToken)
    {
        var positions = await db.FxPositions
            .AsNoTracking()
            .Where(p => p.CompanyId == currentUser.CompanyId)
            .OrderBy(p => p.DueDate == null).ThenBy(p => p.DueDate).ThenBy(p => p.CreatedAt)
            .ToListAsync(cancellationToken);

        var rates = new Dictionary<CurrencyCode, ExchangeRate>();
        foreach (var currency in positions.Select(p => p.Amount.Currency).Distinct())
        {
            var rate = await rateLookup.FindOnOrBeforeAsync(currency, Today(), cancellationToken);
            if (rate is not null)
                rates[currency] = rate;
        }

        return (positions, rates);
    }
}
