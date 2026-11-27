using FinPulse.Domain.Enums;

namespace FinPulse.Domain.Entities;

// Monthly spending limit for one expense category (task 39c), in TRY.
public sealed class Budget
{
    public Guid Id { get; private set; }
    public Guid CompanyId { get; private set; }
    public Guid CategoryId { get; private set; }
    // Always the first day of the month, so (company, category, month) is a clean unique key.
    public DateOnly Month { get; private set; }
    public decimal Amount { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    // For EF Core materialization only.
    private Budget() { }

    public Budget(Category category, DateOnly month, decimal amount, DateTimeOffset createdAt)
    {
        ArgumentNullException.ThrowIfNull(category);

        // "Over budget" only makes sense for spending; income targets would be a different feature.
        if (category.Type != CategoryType.Expense)
            throw new ArgumentException("Budgets are set for expense categories only.", nameof(category));

        if (month == default)
            throw new ArgumentException("Month is required.", nameof(month));

        if (createdAt.Offset != TimeSpan.Zero)
            throw new ArgumentException("CreatedAt must be UTC.", nameof(createdAt));

        Id = Guid.CreateVersion7();
        CompanyId = category.CompanyId;
        CategoryId = category.Id;
        Month = new DateOnly(month.Year, month.Month, 1);
        Amount = ValidAmount(amount);
        CreatedAt = createdAt;
    }

    public void ChangeAmount(decimal amount) => Amount = ValidAmount(amount);

    private static decimal ValidAmount(decimal amount)
    {
        if (amount <= 0)
            throw new ArgumentOutOfRangeException(nameof(amount), amount, "Budget amount must be greater than zero.");

        return Math.Round(amount, 2, MidpointRounding.AwayFromZero);
    }
}
