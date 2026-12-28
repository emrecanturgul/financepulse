using FinPulse.DemoData.Generation;

namespace FinPulse.UnitTests.DemoData;

public sealed class DemoDataInvoiceTests
{
    private static readonly Lazy<DemoDataSet> Default = new(() => new DemoDataGenerator(new DemoDataOptions()).Generate());

    private static DemoDataSet Data => Default.Value;
    private static DateOnly End => new DemoDataOptions().End;

    private static List<InvoiceSpec> Paid => Data.Invoices.Where(i => i.PaidDate is not null).ToList();
    private static List<InvoiceSpec> Open => Data.Invoices.Where(i => i.PaidDate is null).ToList();

    private static int Delay(InvoiceSpec i) => i.PaidDate!.Value.DayNumber - i.DueDate.DayNumber;

    [Fact]
    public void Same_seed_gives_identical_invoices()
    {
        Assert.Equal(Data.Invoices, new DemoDataGenerator(new DemoDataOptions()).Generate().Invoices);
    }

    [Fact]
    public void Every_sales_transaction_is_the_payment_of_exactly_one_invoice()
    {
        var sales = Data.Transactions.Where(t => t.CategoryName == DemoCategories.Sales)
            .Select(t => (t.Date, t.Amount, Customer: t.Description["Satış faturası - ".Length..])).Order();
        var payments = Paid.Select(i => (Date: i.PaidDate!.Value, i.Amount, Customer: i.CustomerName)).Order();

        Assert.Equal(sales, payments);
    }

    [Fact]
    public void Dates_are_ordered_and_nothing_is_paid_or_issued_after_the_period()
    {
        Assert.All(Data.Invoices, i =>
        {
            Assert.True(i.DueDate >= i.IssueDate, i.Number);
            Assert.True(i.IssueDate <= End, i.Number);
            Assert.True(i.PaidDate is null || (i.PaidDate >= i.IssueDate && i.PaidDate <= End), i.Number);
        });
    }

    [Fact]
    public void Open_invoices_include_overdue_and_not_yet_due_ones()
    {
        // The invoice screen and the delay-risk badge need both.
        Assert.Contains(Open, i => i.DueDate < End);
        Assert.Contains(Open, i => i.DueDate > End);
        Assert.InRange(Open.Count, 20, 120);
    }

    [Fact]
    public void Invoice_numbers_are_unique_and_follow_the_issue_date()
    {
        Assert.Equal(Data.Invoices.Count, Data.Invoices.Select(i => i.Number).Distinct().Count());
        Assert.Equal(Data.Invoices.OrderBy(i => i.IssueDate).ThenBy(i => i.Number, StringComparer.Ordinal), Data.Invoices);
    }

    [Fact]
    public void All_twelve_customers_exist_and_have_enough_history()
    {
        Assert.Equal(12, Data.Customers.Distinct().Count());
        var counts = Paid.GroupBy(i => i.CustomerName).ToDictionary(g => g.Key, g => g.Count());
        Assert.All(Data.Customers, c => Assert.True(counts[c] >= 30, $"{c}: {counts[c]}"));
        Assert.All(Data.Invoices, i => Assert.Contains(i.CustomerName, Data.Customers));
    }

    [Fact]
    public void Delay_is_learnable_from_the_customer_but_not_perfectly()
    {
        // If the customer average explained everything the model of task 101c would be pointless;
        // if it explained nothing there would be nothing to learn.
        var overall = Paid.Average(i => (double)Delay(i));
        var byCustomer = Paid.GroupBy(i => i.CustomerName).ToDictionary(g => g.Key, g => g.Average(i => (double)Delay(i)));
        var overallError = Paid.Average(i => Math.Abs(Delay(i) - overall));
        var customerError = Paid.Average(i => Math.Abs(Delay(i) - byCustomer[i.CustomerName]));

        Assert.InRange(customerError, 2.5, overallError * 0.6);
        Assert.True(byCustomer["Müşteri 12"] > byCustomer["Müşteri 01"] + 30);
    }

    [Fact]
    public void Large_invoices_are_paid_later_than_small_ones_by_the_same_customer()
    {
        var gaps = Paid.GroupBy(i => i.CustomerName).Select(g =>
        {
            var bySize = g.OrderBy(i => i.Amount).Select(i => (double)Delay(i)).ToList();
            var third = bySize.Count / 3;
            return bySize.TakeLast(third).Average() - bySize.Take(third).Average();
        }).ToList();

        Assert.True(gaps.Average() > 1.5, $"average gap {gaps.Average():F1} days");
    }

    [Fact]
    public void Summer_due_dates_are_paid_later_than_december_ones()
    {
        var typical = Paid.GroupBy(i => i.CustomerName).ToDictionary(g => g.Key, g => g.Average(i => (double)Delay(i)));
        double Excess(params int[] months) =>
            Paid.Where(i => months.Contains(i.DueDate.Month)).Average(i => Delay(i) - typical[i.CustomerName]);

        Assert.True(Excess(7, 8) > Excess(12) + 3, $"{Excess(7, 8):F1} vs {Excess(12):F1}");
    }
}
