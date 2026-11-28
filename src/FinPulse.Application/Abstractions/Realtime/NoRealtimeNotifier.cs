using FinPulse.Application.Features.ExchangeRates;

namespace FinPulse.Application.Abstractions.Realtime;

// Default when no transport is registered (unit-test containers, tools); the Api replaces it with the SignalR one.
internal sealed class NoRealtimeNotifier : IRealtimeNotifier
{
    public Task RatesUpdatedAsync(IReadOnlyList<ExchangeRateResponse> rates, long storedTimestamp, CancellationToken cancellationToken) =>
        Task.CompletedTask;

    public Task BudgetThresholdCrossedAsync(Guid companyId, BudgetThresholdCrossedMessage message, CancellationToken cancellationToken) =>
        Task.CompletedTask;
}
