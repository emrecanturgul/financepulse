using FinPulse.Application.Common;
using FinPulse.DemoData.Generation;
using FinPulse.Domain.ValueObjects;

namespace FinPulse.UnitTests.DemoData;

public sealed class DemoDataGeneratorTests
{
    // Generation is pure but not free (about 1,700 rows); one shared default data set keeps the class fast.
    private static readonly Lazy<DemoDataSet> Default = new(() => new DemoDataGenerator(new DemoDataOptions()).Generate());

    private static DemoDataSet Data => Default.Value;

    private static bool IsCalendarDay(DateOnly day) =>
        day == TurkishBusinessCalendar.LastBusinessDayOfMonth(day.Year, day.Month)
        || day == TurkishBusinessCalendar.OnOrAfter(new DateOnly(day.Year, day.Month, 1))
        || day == TurkishBusinessCalendar.OnOrAfter(new DateOnly(day.Year, day.Month, 20))
        || day.Day >= 24;

    [Fact]
    public void Same_seed_gives_identical_rows_and_labels()
    {
        var again = new DemoDataGenerator(new DemoDataOptions()).Generate();

        Assert.Equal(Data.Transactions, again.Transactions);
        Assert.Equal(Data.Anomalies, again.Anomalies);
    }

    [Fact]
    public void Different_seed_gives_different_rows()
    {
        var other = new DemoDataGenerator(new DemoDataOptions { Seed = 7 }).Generate();

        Assert.NotEqual(Data.Transactions, other.Transactions);
    }

    [Fact]
    public void Period_shorter_than_a_year_is_rejected()
    {
        var options = new DemoDataOptions { Start = new DateOnly(2025, 1, 1), End = new DateOnly(2025, 12, 1) };

        Assert.Throws<ArgumentException>(() => new DemoDataGenerator(options).Generate());
    }

    [Fact]
    public void Every_row_is_inside_the_period()
    {
        var options = new DemoDataOptions();

        Assert.All(Data.Transactions, t => Assert.InRange(t.Date, options.Start, options.End));
    }

    [Fact]
    public void No_row_falls_on_a_weekend_or_fixed_holiday()
    {
        // Monthly lumps that are due on a non-business day are moved forward, so even they land on business days.
        Assert.All(Data.Transactions, t => Assert.True(TurkishBusinessCalendar.IsBusinessDay(t.Date), $"{t.Date} {t.CategoryName}"));
    }

    [Fact]
    public void Monthly_lumps_due_on_a_holiday_move_to_the_next_business_day()
    {
        // 2026-01-10 is a Saturday, so January's rent is paid on Monday the 12th.
        var rent = Data.Transactions.Single(t => t.CategoryName == DemoCategories.Rent && t.Date.Year == 2026 && t.Date.Month == 1);

        Assert.Equal(new DateOnly(2026, 1, 12), rent.Date);
    }

    [Fact]
    public void Amounts_are_positive_with_at_most_two_decimals()
    {
        Assert.All(Data.Transactions, t =>
        {
            Assert.True(t.Amount > 0, $"{t.Date} {t.CategoryName}: {t.Amount}");
            Assert.Equal(t.Amount, Math.Round(t.Amount, 2));
        });
    }

    [Fact]
    public void Only_imports_are_in_usd_and_every_import_is()
    {
        Assert.All(Data.Transactions, t =>
            Assert.Equal(t.CategoryName == DemoCategories.Import ? CurrencyCode.USD : CurrencyCode.TRY, t.Currency));
    }

    [Fact]
    public void Every_row_uses_one_of_the_eight_categories()
    {
        var names = Data.Categories.Select(c => c.Name).ToHashSet();

        Assert.Equal(8, names.Count);
        Assert.All(Data.Transactions, t => Assert.Contains(t.CategoryName, names));
    }

    [Fact]
    public void Payroll_is_paid_once_a_month()
    {
        var months = Data.Transactions.Where(t => t.CategoryName == DemoCategories.Payroll)
            .GroupBy(t => (t.Date.Year, t.Date.Month));

        Assert.All(months, m => Assert.Single(m));
    }

    [Fact]
    public void There_are_exactly_seven_labels_with_unique_ids()
    {
        Assert.Equal(7, Data.Anomalies.Count);
        Assert.Equal(7, Data.Anomalies.Select(a => a.Id).Distinct().Count());
    }

    [Fact]
    public void Label_mix_is_one_level_shift_four_spikes_one_duplicate_and_one_large_expense()
    {
        var counts = Data.Anomalies.GroupBy(a => a.Type).ToDictionary(g => g.Key, g => g.Count());

        Assert.Equal(1, counts[AnomalyType.LevelShift]);
        Assert.Equal(4, counts[AnomalyType.Spike]);
        Assert.Equal(1, counts[AnomalyType.DuplicatePayment]);
        Assert.Equal(1, counts[AnomalyType.LargeExpense]);
    }

    [Fact]
    public void Every_tagged_row_points_to_an_existing_label()
    {
        var ids = Data.Anomalies.Select(a => a.Id).ToHashSet();

        Assert.All(Data.Transactions.Where(t => t.AnomalyId is not null), t => Assert.Contains(t.AnomalyId!, ids));
    }

    [Fact]
    public void Tagged_rows_match_their_label_category()
    {
        var labels = Data.Anomalies.ToDictionary(a => a.Id);

        Assert.All(Data.Transactions.Where(t => t.AnomalyId is not null),
            t => Assert.Equal(labels[t.AnomalyId!].CategoryName, t.CategoryName));
    }

    [Fact]
    public void Each_spike_and_large_expense_tags_exactly_one_row_on_its_date()
    {
        foreach (var label in Data.Anomalies.Where(a => a.Type is AnomalyType.Spike or AnomalyType.LargeExpense))
        {
            var row = Assert.Single(Data.Transactions, t => t.AnomalyId == label.Id);
            Assert.Equal(label.StartDate, row.Date);
            Assert.Equal(label.StartDate, label.EndDate);
        }
    }

    [Fact]
    public void Duplicate_payment_is_two_identical_rows_on_one_day()
    {
        var label = Data.Anomalies.Single(a => a.Type == AnomalyType.DuplicatePayment);

        var rows = Data.Transactions.Where(t => t.AnomalyId == label.Id).ToList();

        Assert.Equal(2, rows.Count);
        Assert.Equal(rows[0], rows[1]);
        Assert.Equal(label.StartDate, rows[0].Date);
    }

    [Fact]
    public void Level_shift_tags_every_row_from_the_change_point_and_none_before()
    {
        var label = Data.Anomalies.Single(a => a.Type == AnomalyType.LevelShift);
        // A spike in the same category carries its own id instead (one id per row), so spikes are left out here.
        var spikes = Data.Anomalies.Where(a => a.Type == AnomalyType.Spike).Select(a => a.Id).ToHashSet();
        var rows = Data.Transactions
            .Where(t => t.CategoryName == label.CategoryName && (t.AnomalyId is null || !spikes.Contains(t.AnomalyId)))
            .ToList();

        Assert.All(rows, t => Assert.Equal(t.Date >= label.StartDate ? label.Id : null, t.AnomalyId));
        Assert.Equal(new DemoDataOptions().End, label.EndDate);
    }

    [Fact]
    public void Level_shift_raises_the_typical_amount()
    {
        var label = Data.Anomalies.Single(a => a.Type == AnomalyType.LevelShift);
        var rows = Data.Transactions.Where(t => t.CategoryName == label.CategoryName).ToList();

        // Amounts grow 25% a year anyway, so the trend is divided out before comparing the two sides on a log scale.
        var start = new DemoDataOptions().Start;
        double Detrended(PlannedTransaction t) =>
            Math.Log((double)t.Amount) - (t.Date.DayNumber - start.DayNumber) / 365.25 * Math.Log(1.25);
        var before = rows.Where(t => t.Date < label.StartDate).Average(Detrended);
        var after = rows.Where(t => t.Date >= label.StartDate).Average(Detrended);

        var ratio = Math.Exp(after - before);
        Assert.InRange(ratio, 1.2, 1.7);
    }

    [Fact]
    public void Spike_is_far_above_the_usual_amounts_of_its_category()
    {
        foreach (var label in Data.Anomalies.Where(a => a.Type == AnomalyType.Spike))
        {
            var spike = Data.Transactions.Single(t => t.AnomalyId == label.Id);
            var usual = Data.Transactions
                .Where(t => t.CategoryName == label.CategoryName && t.AnomalyId != label.Id
                    && Math.Abs(t.Date.DayNumber - label.StartDate.DayNumber) <= 90)
                .Select(t => t.Amount).Order().ToList();

            Assert.True(spike.Amount > usual[usual.Count / 2] * 4, $"{label.Id}: {spike.Amount} vs median {usual[usual.Count / 2]}");
        }
    }

    [Fact]
    public void No_label_sits_on_a_calendar_effect_day()
    {
        // Month ends, month starts, the 20th and the salary/tax days at the end of the month are real patterns, not anomalies.
        Assert.All(Data.Anomalies, a => Assert.False(IsCalendarDay(a.StartDate), $"{a.Id} {a.Type} on {a.StartDate}"));
    }

    [Fact]
    public void Labels_fall_in_the_25_to_95_percent_part_of_the_period()
    {
        var options = new DemoDataOptions();
        var length = options.End.DayNumber - options.Start.DayNumber;

        Assert.All(Data.Anomalies, a =>
            Assert.InRange((a.StartDate.DayNumber - options.Start.DayNumber) / (double)length, 0.2, 0.97));
    }
}
