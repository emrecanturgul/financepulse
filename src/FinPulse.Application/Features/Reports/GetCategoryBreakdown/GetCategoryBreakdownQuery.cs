using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Domain.Enums;

namespace FinPulse.Application.Features.Reports.GetCategoryBreakdown;

// Parameter names are the query string names (?from=&to=&type=&valuation=).
public sealed record GetCategoryBreakdownQuery(DateOnly? From, DateOnly? To, CategoryType? Type, string? Valuation = null)
    : IQuery<CategoryBreakdownResponse>;
