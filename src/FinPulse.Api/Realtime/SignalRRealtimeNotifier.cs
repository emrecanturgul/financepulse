using System.Globalization;
using FinPulse.Application.Abstractions.Realtime;
using FinPulse.Application.Features.ExchangeRates;
using Microsoft.AspNetCore.SignalR;

namespace FinPulse.Api.Realtime;

// The only place that knows SignalR: Application and Infrastructure see IRealtimeNotifier.
internal sealed class SignalRRealtimeNotifier(
    IHubContext<FinanceHub> hub,
    TimeProvider timeProvider,
    ILogger<SignalRRealtimeNotifier> logger) : IRealtimeNotifier
{
    public const string RatesUpdated = "ratesUpdated";
    public const string BudgetThresholdCrossed = "budgetThresholdCrossed";

    public async Task RatesUpdatedAsync(IReadOnlyList<ExchangeRateResponse> rates, long storedTimestamp, CancellationToken cancellationToken)
    {
        await hub.Clients.All.SendAsync(RatesUpdated, new RatesUpdatedPayload(PublishedAt(), rates), cancellationToken);

        // Rates stored -> handed to SignalR; the browser adds its own receive time from publishedAt.
        logger.LogInformation("ratesUpdated handed to SignalR {LatencyMs} ms after the rates were stored",
            timeProvider.GetElapsedTime(storedTimestamp).TotalMilliseconds.ToString("0.0", CultureInfo.InvariantCulture));
    }

    public Task BudgetThresholdCrossedAsync(Guid companyId, BudgetThresholdCrossedMessage message, CancellationToken cancellationToken) =>
        hub.Clients.Group(RealtimeGroups.Company(companyId)).SendAsync(
            BudgetThresholdCrossed,
            new BudgetThresholdCrossedPayload(
                PublishedAt(), message.BudgetId, message.CategoryId, message.CategoryName, message.Month,
                message.Threshold, message.Budget, message.Spent, message.Usage),
            cancellationToken);

    // Stamped right before sending; fixed format so every client parses the same ISO 8601 UTC text with milliseconds.
    private string PublishedAt() =>
        timeProvider.GetUtcNow().UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);
}

internal sealed record RatesUpdatedPayload(string PublishedAt, IReadOnlyList<ExchangeRateResponse> Rates);

internal sealed record BudgetThresholdCrossedPayload(
    string PublishedAt, Guid BudgetId, Guid CategoryId, string CategoryName, string Month,
    int Threshold, decimal Budget, decimal Spent, decimal Usage);
