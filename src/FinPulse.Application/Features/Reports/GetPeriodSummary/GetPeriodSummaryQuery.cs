using FinPulse.Application.Abstractions.Messaging;

namespace FinPulse.Application.Features.Reports.GetPeriodSummary;

// GroupBy is text (month|week|day, any case) because the default enum binder is case-sensitive.
// Parameter names are the query string names (?from=&to=&groupBy=&valuation=).
public sealed record GetPeriodSummaryQuery(DateOnly? From, DateOnly? To, string? GroupBy, string? Valuation = null)
    : IQuery<PeriodSummaryResponse>;
