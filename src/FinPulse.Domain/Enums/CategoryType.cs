namespace FinPulse.Domain.Enums;

// Starts at 1 so an unset value (0) is rejected rather than read as Income.
public enum CategoryType
{
    Income = 1,
    Expense = 2
}
