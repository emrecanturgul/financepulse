using System.Collections.Concurrent;
using FinPulse.Application.Abstractions.Realtime;
using FinPulse.Application.Features.ExchangeRates;

namespace FinPulse.IntegrationTests.Infrastructure;

// Wraps the real SignalR notifier of the test host: records every call and can be told to fail,
// to prove a broken push never breaks the business operation.
public sealed class TestRealtimeNotifier(IRealtimeNotifier inner) : IRealtimeNotifier
{
    public ConcurrentQueue<(Guid CompanyId, BudgetThresholdCrossedMessage Message)> BudgetCalls { get; } = new();
    public int RatesCalls;

    public Exception? FailWith { get; set; }

    public void Reset()
    {
        BudgetCalls.Clear();
        Interlocked.Exchange(ref RatesCalls, 0);
        FailWith = null;
    }

    public Task RatesUpdatedAsync(IReadOnlyList<ExchangeRateResponse> rates, long storedTimestamp, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref RatesCalls);
        return FailWith is { } failure ? Task.FromException(failure) : inner.RatesUpdatedAsync(rates, storedTimestamp, cancellationToken);
    }

    public Task BudgetThresholdCrossedAsync(Guid companyId, BudgetThresholdCrossedMessage message, CancellationToken cancellationToken)
    {
        BudgetCalls.Enqueue((companyId, message));
        return FailWith is { } failure ? Task.FromException(failure) : inner.BudgetThresholdCrossedAsync(companyId, message, cancellationToken);
    }
}
