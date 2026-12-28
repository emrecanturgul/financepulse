using FinPulse.Domain.Enums;
using FinPulse.Domain.ValueObjects;

namespace FinPulse.DemoData.Generation;

public enum AnomalyType
{
    Spike = 1,
    LevelShift = 2,
    DuplicatePayment = 3,
    LargeExpense = 4,
}

public sealed record CategorySpec(string Name, CategoryType Type);

// One row before it becomes a domain Transaction. AnomalyId is set on every row an anomaly touches.
public sealed record PlannedTransaction(
    DateOnly Date,
    string CategoryName,
    decimal Amount,
    CurrencyCode Currency,
    string Description,
    string? AnomalyId)
{
    // Set on sales rows only: which customer paid (1-based).
    public int? Customer { get; init; }

    // Name used in the description of sales and raw material rows; empty elsewhere.
    public string Party { get; init; } = "";
}

// Ground truth for task 97. StartDate/EndDate are the same day for point anomalies;
// for a level shift StartDate is the change point and EndDate the last day of the series.
// Magnitude is the multiplier against the normal value (spike, large expense, level shift) or 2 for a duplicate.
public sealed record AnomalyLabel(
    string Id,
    AnomalyType Type,
    string CategoryName,
    DateOnly StartDate,
    DateOnly EndDate,
    double Magnitude,
    string Description);

// A known future payment or collection; direction comes from the category, amounts are in TRY.
public sealed record PlannedFlowSpec(
    string CategoryName,
    string Description,
    decimal Amount,
    RecurrenceFrequency Frequency,
    DateOnly StartDate,
    DateOnly? EndDate);

public sealed record BudgetSpec(string CategoryName, DateOnly Month, decimal Amount);

public sealed record CashPositionSpec(decimal OpeningBalance, DateOnly AsOf, decimal MinimumBuffer);

// PaidDate is null while the invoice is open at the end of the period. Amounts are in TRY.
public sealed record InvoiceSpec(
    string CustomerName,
    string Number,
    decimal Amount,
    DateOnly IssueDate,
    DateOnly DueDate,
    DateOnly? PaidDate);

public sealed record DemoDataSet(
    IReadOnlyList<CategorySpec> Categories,
    IReadOnlyList<PlannedTransaction> Transactions,
    IReadOnlyList<AnomalyLabel> Anomalies,
    IReadOnlyList<PlannedFlowSpec> PlannedFlows,
    IReadOnlyList<BudgetSpec> Budgets,
    CashPositionSpec CashPosition,
    IReadOnlyList<string> Customers,
    IReadOnlyList<InvoiceSpec> Invoices);

public sealed record DemoDataOptions
{
    public int Seed { get; init; } = 20260101;

    // Default period starts where the imported TCMB rates start (late Nov 2023), so USD rows get real rates.
    public DateOnly Start { get; init; } = new(2023, 12, 1);
    public DateOnly End { get; init; } = new(2026, 10, 31);

    // Nominal yearly growth of TRY amounts (inflation plus real growth). Demo assumption, see docs/veri-uretici.md.
    public double AnnualGrowth { get; init; } = 0.25;

    // USD import volumes grow slower than TRY amounts because their TRY value already follows the rate.
    public double UsdAnnualGrowth { get; init; } = 0.08;
}
