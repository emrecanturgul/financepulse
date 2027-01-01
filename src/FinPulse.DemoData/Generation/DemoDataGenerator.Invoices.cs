using System.Globalization;
using FinPulse.Application.Common;

namespace FinPulse.DemoData.Generation;

// Customer invoices behind the sales collections (task 46a). Every sales transaction is the payment of one invoice,
// so invoices and cash can never disagree. The delay pattern is what the model of task 101c has to learn.
public sealed partial class DemoDataGenerator
{
    // Longer than the longest term plus the longest usual delay, so no open invoice is missed.
    private const int CollectionHorizonDays = 180;
    private const int EarliestPayment = -10;
    private const int LatestPayment = 90;

    // TypicalDelay is in days after the due date; Spread is the day-to-day noise around it.
    private sealed record CustomerProfile(int TermDays, double TypicalDelay, double Spread);

    // Index 0 is customer 01. Most pay on time or a little late; a few cause most of the delay, as in real ledgers.
    private static readonly CustomerProfile[] Customers =
    [
        new(30, 0, 2), new(30, 1, 2), new(45, 2, 3), new(60, 0, 3),
        new(30, 5, 3), new(45, 7, 4), new(45, 8, 4), new(60, 12, 5),
        new(30, 20, 6), new(45, 24, 7), new(60, 30, 8),
        new(60, 45, 12),
    ];

    private static string CustomerName(int customer) =>
        string.Create(CultureInfo.InvariantCulture, $"Müşteri {customer:D2}");

    private List<InvoiceSpec> BuildInvoices(List<PlannedTransaction> sortedRows)
    {
        var drafts = new List<InvoiceSpec>();

        var paidStream = Stream(10);
        foreach (var row in sortedRows.Where(r => r.Customer is not null))
            drafts.Add(Invoice(paidStream, row.Customer!.Value, row.Amount, row.Date) with { PaidDate = row.Date });

        // Open invoices are the collections that would arrive after the period. Running the same process forward gives
        // slow payers their natural larger share of the open balance.
        var openStream = Stream(11);
        for (var day = _end.AddDays(1); day <= _end.AddDays(CollectionHorizonDays); day = day.AddDays(1))
        {
            if (!TurkishBusinessCalendar.IsBusinessDay(day))
                continue;

            var (lambda, weight) = SalesPattern(day);
            var count = openStream.Poisson(lambda);
            for (var i = 0; i < count; i++)
            {
                var amount = Round2(openStream.LogNormal(SalesMedian * Growth(day, options.AnnualGrowth) * weight, SalesSigma));
                var invoice = Invoice(openStream, openStream.NextInt(1, Customers.Length + 1), amount, day);
                // Issued after the period means it does not exist yet.
                if (invoice.IssueDate <= _end)
                    drafts.Add(invoice);
            }
        }

        // Numbered by issue date, the way an accounting program does it.
        var nextNumber = new Dictionary<int, int>();
        return drafts
            .OrderBy(i => i.IssueDate)
            .Select(i =>
            {
                var number = nextNumber[i.IssueDate.Year] = nextNumber.GetValueOrDefault(i.IssueDate.Year) + 1;
                return i with { Number = string.Create(CultureInfo.InvariantCulture, $"SF-{i.IssueDate.Year}-{number:D5}") };
            })
            .ToList();
    }

    // Works backwards from the collection date, because the sales transactions already exist and must not move.
    private InvoiceSpec Invoice(Sampler s, int customer, decimal amount, DateOnly collected)
    {
        var profile = Customers[customer - 1];

        // Larger invoices wait longer: about two days per doubling of the usual size.
        var relativeSize = (double)amount / (SalesMedian * Growth(collected, options.AnnualGrowth));
        var sizeEffect = Math.Clamp(2 * Math.Log2(relativeSize), -5, 8);

        var expected = profile.TypicalDelay + sizeEffect + profile.Spread * s.Normal();
        // The month effect belongs to the due month, which is only known once the other effects are removed.
        var dueMonth = collected.AddDays(-(int)Math.Round(expected)).Month;
        var delay = Math.Clamp((int)Math.Round(expected + MonthDelay(dueMonth)), EarliestPayment, LatestPayment);

        var due = collected.AddDays(-delay);
        return new InvoiceSpec(CustomerName(customer), "", amount, due.AddDays(-profile.TermDays), due, null);
    }

    // Summer holidays slow payments down; customers close their books in December and pay sooner.
    private static double MonthDelay(int month) => month switch
    {
        7 or 8 => 5,
        12 => -3,
        _ => 0,
    };
}
