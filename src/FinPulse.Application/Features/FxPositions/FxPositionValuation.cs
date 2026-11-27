using FinPulse.Domain.Entities;
using FinPulse.Domain.Enums;
using FinPulse.Domain.ValueObjects;

namespace FinPulse.Application.Features.FxPositions;

// Pure calculation, no I/O, so it can be unit-tested without a database.
public static class FxPositionValuation
{
    // A liability is closed by buying currency (bank sells: selling rate); an asset by selling it (buying rate).
    public static decimal RateFor(FxPositionKind kind, ExchangeRate rate) =>
        kind == FxPositionKind.Liability ? rate.SellingRate : rate.BuyingRate;

    public static FxPositionResponse Value(FxPosition position, ExchangeRate? rate)
    {
        if (rate is null)
        {
            return new FxPositionResponse(position.Id, position.Kind, position.Amount.Amount, position.Amount.Currency,
                position.Counterparty, position.DueDate, null, null, null);
        }

        var used = RateFor(position.Kind, rate);
        var valueTry = Math.Round(position.Amount.Amount * used, 2, MidpointRounding.AwayFromZero);

        return new FxPositionResponse(position.Id, position.Kind, position.Amount.Amount, position.Amount.Currency,
            position.Counterparty, position.DueDate, used, rate.Date, valueTry);
    }

    public static FxPositionSummaryResponse Summarize(
        IEnumerable<FxPosition> positions, IReadOnlyDictionary<CurrencyCode, ExchangeRate> rates)
    {
        var byCurrency = positions
            .GroupBy(p => p.Amount.Currency)
            .OrderBy(g => g.Key)
            .Select(group =>
            {
                var liabilities = group.Where(p => p.Kind == FxPositionKind.Liability).Sum(p => p.Amount.Amount);
                var assets = group.Where(p => p.Kind == FxPositionKind.Asset).Sum(p => p.Amount.Amount);

                if (!rates.TryGetValue(group.Key, out var rate))
                    return new FxCurrencySummary(group.Key, liabilities, assets, assets - liabilities, null, null);

                // Sum of the rounded per-position values, so the total always equals what the list shows.
                var netTry = group.Sum(p => (p.Kind == FxPositionKind.Asset ? 1 : -1) * Value(p, rate).ValueTry!.Value);
                return new FxCurrencySummary(group.Key, liabilities, assets, assets - liabilities, rate.Date, netTry);
            })
            .ToList();

        return new FxPositionSummaryResponse(byCurrency, byCurrency.Sum(c => c.NetTry ?? 0m));
    }
}
