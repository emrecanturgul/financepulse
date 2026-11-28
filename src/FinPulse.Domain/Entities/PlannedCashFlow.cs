using FinPulse.Domain.Enums;
using FinPulse.Domain.ValueObjects;

namespace FinPulse.Domain.Entities;

// A known future payment or collection (task 39b): salaries, rent, loan instalments, cheques. The cash calendar adds
// these as certain amounts and leaves only the unknown part to the ML forecast.
public sealed class PlannedCashFlow
{
    public Guid Id { get; private set; }
    public Guid CompanyId { get; private set; }
    // Direction (in or out) comes from the category type, exactly like transactions.
    public Guid CategoryId { get; private set; }
    public string Description { get; private set; } = null!;
    public Money Amount { get; private set; } = null!;
    public RecurrenceFrequency Frequency { get; private set; }
    public DateOnly StartDate { get; private set; }
    public DateOnly? EndDate { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    // For EF Core materialization only.
    private PlannedCashFlow() { }

    // Takes the Category itself so CompanyId and CategoryId cannot come from different companies.
    public PlannedCashFlow(
        Category category,
        string description,
        Money amount,
        RecurrenceFrequency frequency,
        DateOnly startDate,
        DateOnly? endDate,
        DateTimeOffset createdAt)
    {
        ArgumentNullException.ThrowIfNull(category);
        ArgumentNullException.ThrowIfNull(amount);

        if (string.IsNullOrWhiteSpace(description))
            throw new ArgumentException("Description is required.", nameof(description));

        if (amount.Amount == 0)
            throw new ArgumentOutOfRangeException(nameof(amount), amount, "Planned amount must be greater than zero.");

        if (!Enum.IsDefined(frequency))
            throw new ArgumentOutOfRangeException(nameof(frequency), frequency, "Unknown frequency.");

        if (startDate == default)
            throw new ArgumentException("Start date is required.", nameof(startDate));

        // A one-off item has no range; for repeating ones the end must not come before the start.
        if (frequency == RecurrenceFrequency.Once && endDate is not null)
            throw new ArgumentException("A one-off item cannot have an end date.", nameof(endDate));

        if (endDate < startDate)
            throw new ArgumentException("End date cannot be before the start date.", nameof(endDate));

        if (createdAt.Offset != TimeSpan.Zero)
            throw new ArgumentException("CreatedAt must be UTC.", nameof(createdAt));

        Id = Guid.CreateVersion7();
        CompanyId = category.CompanyId;
        CategoryId = category.Id;
        Description = description.Trim();
        Amount = amount;
        Frequency = frequency;
        StartDate = startDate;
        EndDate = endDate;
        CreatedAt = createdAt;
    }

    // Due dates inside [from, to]. Calendar dates as agreed; moving a weekend due date to the next business day is the
    // cash calendar's job (task 91a), because banks and contracts differ.
    public IEnumerable<DateOnly> OccurrencesBetween(DateOnly from, DateOnly to)
    {
        var last = EndDate is { } end && end < to ? end : to;

        for (var index = FirstIndexNear(from); ; index++)
        {
            var date = NthOccurrence(index);
            if (date is null || date > last)
                yield break;

            if (date >= from)
                yield return date.Value;
        }
    }

    // Starts at (or just before) the window instead of the first occurrence, so the cost depends on the window size,
    // not on how old the item is. The index returned here is dated on or before "from", so no occurrence is skipped.
    private int FirstIndexNear(DateOnly from)
    {
        if (from <= StartDate)
            return 0;

        return Frequency switch
        {
            RecurrenceFrequency.Weekly => (from.DayNumber - StartDate.DayNumber) / 7,
            RecurrenceFrequency.Monthly => Math.Max(0, (from.Year - StartDate.Year) * 12 + from.Month - StartDate.Month - 1),
            RecurrenceFrequency.Yearly => Math.Max(0, from.Year - StartDate.Year - 1),
            _ => 0,
        };
    }

    private DateOnly? NthOccurrence(int index) => Frequency switch
    {
        RecurrenceFrequency.Once => index == 0 ? StartDate : null,
        RecurrenceFrequency.Weekly => StartDate.AddDays(7 * index),
        // Day 31 falls back to the month's last day (salary "on the 31st" is paid on the 30th in April), every month anew.
        RecurrenceFrequency.Monthly => OnDayOrLast(StartDate.AddMonths(index), StartDate.Day),
        RecurrenceFrequency.Yearly => OnDayOrLast(StartDate.AddYears(index), StartDate.Day),
        _ => null,
    };

    private static DateOnly OnDayOrLast(DateOnly monthAnchor, int day) =>
        new(monthAnchor.Year, monthAnchor.Month, Math.Min(day, DateTime.DaysInMonth(monthAnchor.Year, monthAnchor.Month)));
}
