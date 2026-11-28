using FinPulse.Domain.Entities;
using FinPulse.Domain.Enums;
using FinPulse.Domain.ValueObjects;

namespace FinPulse.UnitTests.Domain;

public sealed class CashPlanningTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid CompanyId = Guid.NewGuid();

    private static Category Expense(string name = "Personel Giderleri") => new(CompanyId, name, CategoryType.Expense);
    private static Category Income() => new(CompanyId, "Satış Gelirleri", CategoryType.Income);

    private static PlannedCashFlow Plan(RecurrenceFrequency frequency, DateOnly start, DateOnly? end = null) =>
        new(Expense(), "Maaşlar", new Money(100_000m, CurrencyCode.TRY), frequency, start, end, Now);

    private static DateOnly D(int y, int m, int d) => new(y, m, d);

    // ---------- Company cash position ----------

    [Fact]
    public void Cash_position_accepts_an_overdraft_and_rounds_to_kurus()
    {
        var company = new Company("Demo", null, Now);

        company.SetCashPosition(-12_345.675m, D(2026, 1, 1), 50_000m);

        Assert.Equal(-12_345.68m, company.OpeningBalance);
        Assert.Equal(D(2026, 1, 1), company.OpeningBalanceDate);
        Assert.Equal(50_000m, company.MinimumCashBuffer);
    }

    [Fact]
    public void Cash_buffer_cannot_be_negative() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new Company("Demo", null, Now).SetCashPosition(0, D(2026, 1, 1), -1));

    // ---------- Planned cash flows ----------

    [Fact]
    public void One_off_item_occurs_once_inside_the_window()
    {
        var cheque = Plan(RecurrenceFrequency.Once, D(2026, 3, 15));

        Assert.Equal([D(2026, 3, 15)], cheque.OccurrencesBetween(D(2026, 1, 1), D(2026, 12, 31)));
        Assert.Empty(cheque.OccurrencesBetween(D(2026, 4, 1), D(2026, 12, 31)));
    }

    [Fact]
    public void Monthly_on_the_31st_falls_back_to_the_last_day_each_month()
    {
        var salary = Plan(RecurrenceFrequency.Monthly, D(2026, 1, 31));

        Assert.Equal(
            [D(2026, 1, 31), D(2026, 2, 28), D(2026, 3, 31), D(2026, 4, 30)],
            salary.OccurrencesBetween(D(2026, 1, 1), D(2026, 4, 30)));
    }

    [Fact]
    public void Weekly_repeats_every_seven_days_and_respects_the_window_start()
    {
        var plan = Plan(RecurrenceFrequency.Weekly, D(2026, 1, 5));

        Assert.Equal([D(2026, 1, 19), D(2026, 1, 26)], plan.OccurrencesBetween(D(2026, 1, 13), D(2026, 1, 31)));
    }

    [Fact]
    public void Yearly_on_29_february_uses_28_february_in_other_years()
    {
        var plan = Plan(RecurrenceFrequency.Yearly, D(2024, 2, 29));

        Assert.Equal([D(2024, 2, 29), D(2025, 2, 28), D(2026, 2, 28)], plan.OccurrencesBetween(D(2024, 1, 1), D(2026, 12, 31)));
    }

    [Fact]
    public void End_date_stops_the_series()
    {
        var loan = Plan(RecurrenceFrequency.Monthly, D(2026, 1, 10), D(2026, 3, 10));

        Assert.Equal([D(2026, 1, 10), D(2026, 2, 10), D(2026, 3, 10)], loan.OccurrencesBetween(D(2026, 1, 1), D(2027, 1, 1)));
    }

    [Fact]
    public void One_off_item_with_an_end_date_is_rejected() =>
        Assert.Throws<ArgumentException>(() => Plan(RecurrenceFrequency.Once, D(2026, 1, 1), D(2026, 2, 1)));

    [Fact]
    public void End_before_start_is_rejected() =>
        Assert.Throws<ArgumentException>(() => Plan(RecurrenceFrequency.Monthly, D(2026, 2, 1), D(2026, 1, 1)));

    [Fact]
    public void Planned_item_takes_company_and_category_from_the_category()
    {
        var category = Income();
        var plan = new PlannedCashFlow(category, "Kira geliri", new Money(5_000m, CurrencyCode.TRY), RecurrenceFrequency.Monthly, D(2026, 1, 1), null, Now);

        Assert.Equal(category.CompanyId, plan.CompanyId);
        Assert.Equal(category.Id, plan.CategoryId);
    }

    // ---------- Budgets ----------

    [Fact]
    public void Budget_month_is_normalized_to_the_first_day()
    {
        var budget = new Budget(Expense(), D(2026, 5, 17), 25_000.555m, Now);

        Assert.Equal(D(2026, 5, 1), budget.Month);
        Assert.Equal(25_000.56m, budget.Amount);
    }

    [Fact]
    public void Budget_for_an_income_category_is_rejected() =>
        Assert.Throws<ArgumentException>(() => new Budget(Income(), D(2026, 5, 1), 1m, Now));

    [Fact]
    public void Budget_amount_must_be_positive()
    {
        var budget = new Budget(Expense(), D(2026, 5, 1), 1m, Now);

        Assert.Throws<ArgumentOutOfRangeException>(() => budget.ChangeAmount(0));
    }

    // ---------- Counterparties and invoices ----------

    private static Invoice NewInvoice(DateOnly issue, DateOnly due) =>
        new(new Counterparty(CompanyId, "ACME Ltd.", CounterpartyKind.Customer, null, Now),
            "FTR-2026-001", new Money(10_000m, CurrencyCode.TRY), issue, due, Now);

    [Fact]
    public void Delay_is_computed_from_due_and_paid_dates()
    {
        var invoice = NewInvoice(D(2026, 1, 1), D(2026, 1, 31));
        Assert.Null(invoice.DelayDays);

        invoice.MarkPaid(D(2026, 2, 12));

        Assert.Equal(12, invoice.DelayDays);
    }

    [Fact]
    public void Early_payment_gives_a_negative_delay()
    {
        var invoice = NewInvoice(D(2026, 1, 1), D(2026, 1, 31));

        invoice.MarkPaid(D(2026, 1, 25));

        Assert.Equal(-6, invoice.DelayDays);
    }

    [Fact]
    public void Invoice_cannot_be_paid_twice()
    {
        var invoice = NewInvoice(D(2026, 1, 1), D(2026, 1, 31));
        invoice.MarkPaid(D(2026, 2, 1));

        Assert.Throws<InvalidOperationException>(() => invoice.MarkPaid(D(2026, 2, 5)));
    }

    [Fact]
    public void Due_before_issue_is_rejected() =>
        Assert.Throws<ArgumentException>(() => NewInvoice(D(2026, 2, 1), D(2026, 1, 1)));

    // Expansion starts near "from" instead of the first occurrence (S-11); it must give exactly what walking from the
    // start gives, including the day-31 and 29-February fallbacks.
    [Theory]
    [InlineData(RecurrenceFrequency.Weekly)]
    [InlineData(RecurrenceFrequency.Monthly)]
    [InlineData(RecurrenceFrequency.Yearly)]
    [InlineData(RecurrenceFrequency.Once)]
    public void Expansion_from_a_late_window_matches_walking_from_the_start(RecurrenceFrequency frequency)
    {
        foreach (var start in new[] { D(2001, 1, 31), D(2004, 2, 29), D(2010, 6, 15) })
        {
            var plan = Plan(frequency, start);
            var all = plan.OccurrencesBetween(start, D(2031, 12, 31)).ToList();

            for (var from = D(2026, 1, 1); from <= D(2027, 3, 1); from = from.AddDays(1))
            {
                var to = from.AddDays(40);
                Assert.Equal(all.Where(d => d >= from && d <= to), plan.OccurrencesBetween(from, to));
            }
        }
    }
}
