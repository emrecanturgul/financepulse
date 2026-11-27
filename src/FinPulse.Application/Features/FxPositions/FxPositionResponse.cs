using FinPulse.Domain.Enums;
using FinPulse.Domain.ValueObjects;

namespace FinPulse.Application.Features.FxPositions;

// RateUsed, RateDate and ValueTry are null while no rate has been imported for the currency.
public sealed record FxPositionResponse(
    Guid Id,
    FxPositionKind Kind,
    decimal Amount,
    CurrencyCode Currency,
    string? Counterparty,
    DateOnly? DueDate,
    decimal? RateUsed,
    DateOnly? RateDate,
    decimal? ValueTry);

// Net = assets - liabilities, so a negative value is an open (short) FX liability. NetTry is null without a rate.
public sealed record FxCurrencySummary(
    CurrencyCode Currency,
    decimal Liabilities,
    decimal Assets,
    decimal Net,
    DateOnly? RateDate,
    decimal? NetTry);

// TotalNetTry covers only currencies that have a rate; check RateDate/NetTry per currency for gaps.
public sealed record FxPositionSummaryResponse(IReadOnlyList<FxCurrencySummary> ByCurrency, decimal TotalNetTry);
