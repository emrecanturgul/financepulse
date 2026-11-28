using FinPulse.Application.Features.ExchangeRates;

namespace FinPulse.Application.Abstractions.Realtime;

// Pushes events to connected browsers. Application knows the messages, not the transport (SignalR lives in Api).
public interface IRealtimeNotifier
{
    // To every connection: rates are shared reference data. storedTimestamp is TimeProvider.GetTimestamp() taken
    // right after the rates were stored, so the implementation can log how long the hand-over to the transport took.
    Task RatesUpdatedAsync(IReadOnlyList<ExchangeRateResponse> rates, long storedTimestamp, CancellationToken cancellationToken);

    // Only to the connections of that company.
    Task BudgetThresholdCrossedAsync(Guid companyId, BudgetThresholdCrossedMessage message, CancellationToken cancellationToken);
}

// Month is "YYYY-MM"; Threshold is 80 or 100; Usage = Spent / Budget (4 decimals), the same figure as GET /api/budgets/usage.
public sealed record BudgetThresholdCrossedMessage(
    Guid BudgetId, Guid CategoryId, string CategoryName, string Month, int Threshold, decimal Budget, decimal Spent, decimal Usage);
