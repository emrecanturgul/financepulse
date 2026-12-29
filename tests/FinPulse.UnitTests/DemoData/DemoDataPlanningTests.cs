using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using FinPulse.DemoData.Generation;
using FinPulse.Domain.Enums;

namespace FinPulse.UnitTests.DemoData;

public sealed class DemoDataPlanningTests
{
    private static readonly Lazy<DemoDataSet> Default = new(() => new DemoDataGenerator(new DemoDataOptions()).Generate());

    private static DemoDataSet Data => Default.Value;

    [Fact]
    public void Planned_flows_all_start_after_the_period()
    {
        // A planned item dated inside the period would be counted twice: once as a plan, once as a transaction.
        Assert.All(Data.PlannedFlows, p => Assert.True(p.StartDate > new DemoDataOptions().End, $"{p.Description} {p.StartDate}"));
    }

    [Fact]
    public void Planned_rent_continues_the_history_and_never_overlaps()
    {
        var lastPaid = Data.Transactions.Last(t => t.CategoryName == DemoCategories.Rent);
        var rent = Data.PlannedFlows.Where(p => p.CategoryName == DemoCategories.Rent).ToList();

        Assert.Equal(2, rent.Count);
        Assert.Equal(lastPaid.Amount, rent[0].Amount);
        Assert.True(rent[0].EndDate < rent[1].StartDate);
        Assert.Equal(1.25, (double)(rent[1].Amount / rent[0].Amount), 0.001);
    }

    [Fact]
    public void Planned_payroll_is_close_to_the_last_salary_payment()
    {
        var lastPaid = Data.Transactions.Last(t => t.CategoryName == DemoCategories.Payroll);
        var planned = Assert.Single(Data.PlannedFlows, p => p.CategoryName == DemoCategories.Payroll);

        Assert.InRange((double)(planned.Amount / lastPaid.Amount), 0.93, 1.10);
    }

    [Theory]
    [InlineData(2025, 12, 31)]
    [InlineData(2026, 2, 28)]
    [InlineData(2026, 6, 9)]
    public void Planned_flows_stay_after_the_period_for_any_end_date(int year, int month, int day)
    {
        var end = new DateOnly(year, month, day);
        var data = new DemoDataGenerator(new DemoDataOptions { End = end }).Generate();

        Assert.All(data.PlannedFlows, p => Assert.True(p.StartDate > end && (p.EndDate is null || p.EndDate >= p.StartDate)));
        Assert.Equal(end, data.CashPosition.AsOf);
    }

    [Fact]
    public void Budgets_are_unique_and_cover_twelve_past_and_three_future_months()
    {
        var months = Data.Budgets.Select(b => b.Month).Distinct().Order().ToList();

        Assert.Equal(Data.Budgets.Count, Data.Budgets.Select(b => (b.CategoryName, b.Month)).Distinct().Count());
        Assert.Equal(15, months.Count);
        Assert.Equal(new DateOnly(2025, 11, 1), months[0]);
        Assert.Equal(new DateOnly(2027, 1, 1), months[^1]);
        Assert.All(Data.Budgets, b => Assert.True(b.Amount > 0));
    }

    [Fact]
    public void Budgets_exist_only_for_expense_categories()
    {
        var expenses = Data.Categories.Where(c => c.Type == CategoryType.Expense).Select(c => c.Name).ToHashSet();

        Assert.All(Data.Budgets, b => Assert.Contains(b.CategoryName, expenses));
    }

    [Fact]
    public void Steady_categories_stay_within_budget_while_raw_material_sometimes_exceeds_it()
    {
        var spent = Data.Transactions
            .GroupBy(t => (t.CategoryName, Month: new DateOnly(t.Date.Year, t.Date.Month, 1)))
            .ToDictionary(g => g.Key, g => g.Sum(t => t.Amount));
        bool IsOver(BudgetSpec b) => spent.GetValueOrDefault((b.CategoryName, b.Month)) > b.Amount;

        Assert.DoesNotContain(Data.Budgets, b => b.CategoryName is DemoCategories.Payroll or DemoCategories.Rent && IsOver(b));
        // Both outcomes must appear, otherwise the budget screen has nothing to show.
        var rawMaterial = Data.Budgets.Where(b => b.CategoryName == DemoCategories.RawMaterial).ToList();
        Assert.Contains(rawMaterial, IsOver);
        Assert.Contains(rawMaterial, b => spent.ContainsKey((b.CategoryName, b.Month)) && !IsOver(b));
    }

    [Fact]
    public void Opening_balance_is_above_the_minimum_buffer()
    {
        // Starting below the buffer would make the cash shortage date trivially "today".
        Assert.True(Data.CashPosition.OpeningBalance > Data.CashPosition.MinimumBuffer);
    }

    [Fact]
    public void Default_transactions_match_the_pinned_fingerprint()
    {
        // Anomaly results (task 97) are only comparable over time if the default rows never change by accident.
        // Descriptions are left out: they may be reworded without affecting the amounts.
        var text = string.Join('\n', Data.Transactions.Select(t => string.Create(CultureInfo.InvariantCulture,
            $"{t.Date:yyyy-MM-dd}|{t.CategoryName}|{t.Amount:F2}|{t.Currency}|{t.AnomalyId}")));

        Assert.Equal("0C78C33715086452", Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..16]);
    }
}
