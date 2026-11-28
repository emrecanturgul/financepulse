using FinPulse.Domain.Enums;

namespace FinPulse.Application.Features.Reports.GetCategoryBreakdown;

public sealed record CategoryBreakdownResponse(
    DateOnly From,
    DateOnly To,
    CategoryType Type,
    decimal Total,
    IReadOnlyList<CategoryBreakdownItem> Items,
    string Valuation,
    string? CpiBaseMonth,
    IReadOnlyList<string> MonthsWithoutCpi);

public sealed record CategoryBreakdownItem(
    Guid CategoryId,
    string CategoryName,
    decimal Amount,
    decimal Share,
    int TransactionCount);
