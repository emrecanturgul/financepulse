using System.Globalization;
using FinPulse.Domain.Enums;
using FinPulse.Domain.ValueObjects;

namespace FinPulse.DemoData.Generation;

public static class DemoCategories
{
    public const string Sales = "Satış Gelirleri";
    public const string Payroll = "Personel Giderleri";
    public const string Rent = "Kira";
    public const string RawMaterial = "Hammadde";
    public const string Energy = "Enerji";
    public const string Tax = "Vergi ve Harçlar";
    public const string Import = "İthalat";
    public const string General = "Genel Giderler";

    public static readonly IReadOnlyList<CategorySpec> All =
    [
        new(Sales, CategoryType.Income),
        new(Payroll, CategoryType.Expense),
        new(Rent, CategoryType.Expense),
        new(RawMaterial, CategoryType.Expense),
        new(Energy, CategoryType.Expense),
        new(Tax, CategoryType.Expense),
        new(Import, CategoryType.Expense),
        new(General, CategoryType.Expense),
    ];
}

// Pure and deterministic: the same options always give the same rows and labels. No database, no clock.
// Every number below is explained in docs/veri-uretici.md.
public sealed partial class DemoDataGenerator(DemoDataOptions options)
{
    // Median single-transaction sizes at the start of the period, in TRY (USD for imports).
    private const double SalesMedian = 210_000;
    private const double RawMaterialMedian = 170_000;
    private const double GeneralMedian = 15_000;
    private const double ImportMedianUsd = 38_000;
    private const double PayrollBase = 1_500_000;
    private const double RentBase = 240_000;
    private const double EnergyBase = 250_000;

    private const double SalesSigma = 1.0;
    private const double RawMaterialSigma = 1.0;
    private const double GeneralSigma = 0.9;
    private const double ImportSigma = 0.5;

    private const double SalesPerDay = 1.1;
    private const double RawMaterialPerDay = 0.4;
    private const double GeneralPerDay = 0.35;

    private const double LevelShiftFactor = 1.4;

    // Weekday weights (Mon..Fri). The real data shows almost no weekday effect, so the spread is small on purpose.
    private static readonly double[] WeekdayWeight = [0.97, 1.00, 1.01, 1.03, 0.99];

    private readonly DateOnly _start = options.Start;
    private readonly DateOnly _end = options.End;

    private sealed record AnomalyPlan(string Id, AnomalyType Type, string Category, DateOnly Date, double Magnitude);

    public DemoDataSet Generate()
    {
        if (_end < _start.AddDays(364))
            throw new ArgumentException("The period must cover at least one year so anomalies and yearly effects fit.");

        var days = EnumerateBusinessDays();
        var plans = PlanAnomalies(days);

        var rows = new List<PlannedTransaction>();
        var salesByMonth = GenerateSales(days, rows);
        GenerateRawMaterial(days, rows, plans);
        GenerateGeneral(days, rows);
        GenerateImports(days, rows);
        GeneratePayroll(rows);
        GenerateRent(rows, plans);
        GenerateEnergy(rows, plans);
        GenerateTax(rows, salesByMonth);
        AddSpikes(rows, plans);

        var order = DemoCategories.All.Select((c, i) => (c.Name, i)).ToDictionary(x => x.Name, x => x.i);
        // OrderBy is stable, so rows of one category and day keep their generation order.
        var sorted = rows
            .OrderBy(r => r.Date)
            .ThenBy(r => order[r.CategoryName])
            .ToList();

        return new DemoDataSet(DemoCategories.All, sorted, BuildLabels(plans),
            BuildPlannedFlows(), BuildBudgets(plans), BuildCashPosition(),
            Enumerable.Range(1, Customers.Length).Select(CustomerName).ToList(), BuildInvoices(sorted));
    }

    // ---- calendar ----

    private List<DateOnly> EnumerateBusinessDays()
    {
        var days = new List<DateOnly>();
        for (var d = _start; d <= _end; d = d.AddDays(1))
        {
            if (TurkishBusinessCalendar.IsBusinessDay(d))
                days.Add(d);
        }

        return days;
    }

    private double Growth(DateOnly date, double rate) =>
        Math.Pow(1.0 + rate, (date.DayNumber - _start.DayNumber) / 365.25);

    // One stream per category, so changing one category never shifts the random numbers of another.
    private Sampler Stream(int index) => new(new Random(unchecked(options.Seed * 1_000_003 + index)));

    private bool InRange(DateOnly date) => date >= _start && date <= _end;

    // Monthly lumps fall on a fixed day of month, moved forward to the next business day.
    private static DateOnly PaymentDate(int year, int month, int day) =>
        TurkishBusinessCalendar.OnOrAfter(new DateOnly(year, month, day));

    private IEnumerable<(int Year, int Month)> Months()
    {
        for (var m = new DateOnly(_start.Year, _start.Month, 1); m <= _end; m = m.AddMonths(1))
            yield return (m.Year, m.Month);
    }

    // ---- anomaly plan ----

    private List<AnomalyPlan> PlanAnomalies(List<DateOnly> days)
    {
        var random = Stream(99);

        // Anomalies live in 25%..95% of the period so every model has clean history to learn from.
        var first = (int)(days.Count * 0.25);
        var slotWidth = (int)(days.Count * 0.70 / 7);

        // The level shift takes slot 2 (about 45-55% into the period) so enough data follows it.
        var otherSlots = new List<int> { 0, 1, 3, 4, 5, 6 };
        random.Shuffle(otherSlots);

        DateOnly PickDay(int slot)
        {
            var lo = first + slot * slotWidth + slotWidth / 10;
            var hi = first + (slot + 1) * slotWidth - slotWidth / 10;
            // Calendar-driven days are real patterns, not anomalies, so they stay clean.
            var candidates = days.Skip(lo).Take(hi - lo).Where(IsPlainDay).ToList();
            return candidates[random.NextInt(0, candidates.Count)];
        }

        DateOnly PickPayment(int slot, int dayOfMonth)
        {
            var mid = days[first + slot * slotWidth + slotWidth / 2];
            return PaymentDate(mid.Year, mid.Month, dayOfMonth);
        }

        var raw = new List<(AnomalyType Type, string Category, DateOnly Date, double Magnitude)>
        {
            (AnomalyType.LevelShift, DemoCategories.RawMaterial, PickDay(2), LevelShiftFactor),
            (AnomalyType.Spike, DemoCategories.Sales, PickDay(otherSlots[0]), 9 + 5 * random.NextDouble()),
            (AnomalyType.Spike, DemoCategories.RawMaterial, PickDay(otherSlots[1]), 8 + 5 * random.NextDouble()),
            (AnomalyType.Spike, DemoCategories.RawMaterial, PickDay(otherSlots[2]), 8 + 5 * random.NextDouble()),
            (AnomalyType.Spike, DemoCategories.General, PickDay(otherSlots[3]), 25 + 15 * random.NextDouble()),
            (AnomalyType.DuplicatePayment, DemoCategories.Rent, PickPayment(otherSlots[4], 10), 2.0),
            (AnomalyType.LargeExpense, DemoCategories.Energy, PickPayment(otherSlots[5], 15), 4.5 + 1.5 * random.NextDouble()),
        };

        return raw
            .OrderBy(a => a.Date)
            .Select((a, i) => new AnomalyPlan(
                string.Create(CultureInfo.InvariantCulture, $"A{i + 1:D2}"), a.Type, a.Category, a.Date, Math.Round(a.Magnitude, 2)))
            .ToList();
    }

    private static bool IsPlainDay(DateOnly day)
    {
        var lastBusinessDay = TurkishBusinessCalendar.LastBusinessDayOfMonth(day.Year, day.Month);
        var firstBusinessDay = TurkishBusinessCalendar.OnOrAfter(new DateOnly(day.Year, day.Month, 1));
        var twentieth = TurkishBusinessCalendar.OnOrAfter(new DateOnly(day.Year, day.Month, 20));
        return day != lastBusinessDay && day != firstBusinessDay && day != twentieth && day.Day < 24;
    }

    // ---- categories ----

    private Dictionary<(int Year, int Month), double> GenerateSales(List<DateOnly> days, List<PlannedTransaction> rows)
    {
        var s = Stream(1);
        var monthly = new Dictionary<(int, int), double>();

        foreach (var day in days)
        {
            var (lambda, amountWeight) = SalesPattern(day);
            var count = s.Poisson(lambda);
            for (var i = 0; i < count; i++)
            {
                var amount = s.LogNormal(SalesMedian * Growth(day, options.AnnualGrowth) * amountWeight, SalesSigma);
                var customer = s.NextInt(1, Customers.Length + 1);
                rows.Add(Row(day, DemoCategories.Sales, amount, SalesDescription(customer)) with { Customer = customer });
                monthly[(day.Year, day.Month)] = monthly.GetValueOrDefault((day.Year, day.Month)) + (double)Round2(amount);
            }
        }

        return monthly;
    }

    private static string SalesDescription(int customer) => $"Satış faturası - {CustomerName(customer)}";

    private static (double Lambda, double AmountWeight) SalesPattern(DateOnly day)
    {
        var lambda = SalesPerDay;
        var amountWeight = WeekdayWeight[(int)day.DayOfWeek - 1];

        if (day == TurkishBusinessCalendar.LastBusinessDayOfMonth(day.Year, day.Month))
        {
            // Month-end collections: mean absolute net flow is about 2.7x a normal day in the real data.
            lambda *= 2.5;
            amountWeight *= 1.5;
            // Year-end collection push: December's last day is about 5.8x a normal month-end in the real data.
            if (day.Month == 12)
                amountWeight *= 2.6;
        }
        else if (day == TurkishBusinessCalendar.OnOrAfter(new DateOnly(day.Year, day.Month, 20)))
        {
            lambda *= 1.4;
        }

        return (lambda, amountWeight);
    }

    private void GenerateRawMaterial(List<DateOnly> days, List<PlannedTransaction> rows, List<AnomalyPlan> plans)
    {
        var s = Stream(2);
        var shift = plans.Single(p => p.Type == AnomalyType.LevelShift);

        foreach (var day in days)
        {
            var count = s.Poisson(RawMaterialPerDay);
            for (var i = 0; i < count; i++)
            {
                var shifted = day >= shift.Date;
                var median = RawMaterialMedian * Growth(day, options.AnnualGrowth) * (shifted ? shift.Magnitude : 1.0);
                var supplier = s.NextInt(1, 9);
                rows.Add(Row(day, DemoCategories.RawMaterial, s.LogNormal(median, RawMaterialSigma),
                    string.Create(CultureInfo.InvariantCulture, $"Hammadde alımı - Tedarikçi {supplier:D2}"),
                    shifted ? shift.Id : null));
            }
        }
    }

    private void GenerateGeneral(List<DateOnly> days, List<PlannedTransaction> rows)
    {
        var s = Stream(3);
        foreach (var day in days)
        {
            var count = s.Poisson(GeneralPerDay);
            for (var i = 0; i < count; i++)
                rows.Add(Row(day, DemoCategories.General, s.LogNormal(GeneralMedian * Growth(day, options.AnnualGrowth), GeneralSigma), "Genel gider"));
        }
    }

    private void GenerateImports(List<DateOnly> days, List<PlannedTransaction> rows)
    {
        var s = Stream(4);
        foreach (var (year, month) in Months())
        {
            var monthDays = days.Where(d => d.Year == year && d.Month == month).ToList();
            if (monthDays.Count == 0)
                continue;

            // One or two supplier payments a month, each on a random business day.
            var count = 1 + (s.NextDouble() < 0.6 ? 1 : 0);
            for (var i = 0; i < count; i++)
            {
                var day = monthDays[s.NextInt(0, monthDays.Count)];
                var usd = s.LogNormal(ImportMedianUsd * Growth(day, options.UsdAnnualGrowth), ImportSigma);
                // Amount is in USD; the seeder converts it to TRY with the TCMB rate of that day.
                rows.Add(new PlannedTransaction(day, DemoCategories.Import, Round2(usd), CurrencyCode.USD,
                    "Yurt dışı tedarikçi ödemesi (USD)", null));
            }
        }
    }

    private void GeneratePayroll(List<PlannedTransaction> rows)
    {
        var s = Stream(5);
        foreach (var (year, month) in Months())
        {
            var date = PaymentDate(year, month, 25);
            if (!InRange(date))
                continue;

            var amount = PayrollBase * Growth(date, options.AnnualGrowth) * (1 + 0.015 * s.Normal());
            rows.Add(Row(date, DemoCategories.Payroll, amount, string.Create(CultureInfo.InvariantCulture, $"Maaş ödemesi {year}-{month:D2}")));
        }
    }

    private void GenerateRent(List<PlannedTransaction> rows, List<AnomalyPlan> plans)
    {
        var duplicate = plans.Single(p => p.Type == AnomalyType.DuplicatePayment);
        foreach (var (year, month) in Months())
        {
            var date = PaymentDate(year, month, 10);
            if (!InRange(date))
                continue;

            var amount = (double)RentAmount(year);
            var description = string.Create(CultureInfo.InvariantCulture, $"Kira ödemesi {year}-{month:D2}");
            var tag = date == duplicate.Date ? duplicate.Id : null;
            rows.Add(Row(date, DemoCategories.Rent, amount, description, tag));
            if (tag is not null)
                rows.Add(Row(date, DemoCategories.Rent, amount, description, tag));
        }
    }

    // Rent steps up once a year in January and is otherwise constant.
    private decimal RentAmount(int year) => RoundTo(RentBase * Math.Pow(1 + options.AnnualGrowth, year - _start.Year), 100);

    // Winter bills are higher.
    private static double EnergySeason(int month) => 1 + 0.20 * Math.Cos(2 * Math.PI * (month - 1) / 12.0);

    private void GenerateEnergy(List<PlannedTransaction> rows, List<AnomalyPlan> plans)
    {
        var s = Stream(6);
        var large = plans.Single(p => p.Type == AnomalyType.LargeExpense);
        foreach (var (year, month) in Months())
        {
            var date = PaymentDate(year, month, 15);
            if (!InRange(date))
                continue;

            // Noise is small because energy is a stable category.
            var amount = EnergyBase * Growth(date, options.AnnualGrowth) * EnergySeason(month) * (1 + 0.05 * s.Normal());
            var isLarge = date == large.Date;
            rows.Add(Row(date, DemoCategories.Energy, isLarge ? amount * large.Magnitude : amount,
                string.Create(CultureInfo.InvariantCulture, $"Elektrik ve doğalgaz faturası {year}-{month:D2}"),
                isLarge ? large.Id : null));
        }
    }

    private void GenerateTax(List<PlannedTransaction> rows, Dictionary<(int Year, int Month), double> salesByMonth)
    {
        var s = Stream(7);
        double SalesOf(DateOnly month) => salesByMonth.GetValueOrDefault((month.Year, month.Month));

        foreach (var (year, month) in Months())
        {
            var thisMonth = new DateOnly(year, month, 1);

            // VAT and social security for the previous month; the first month falls back to its own sales.
            var basis = SalesOf(thisMonth.AddMonths(-1));
            if (basis == 0)
                basis = SalesOf(thisMonth);

            var date = PaymentDate(year, month, 26);
            if (InRange(date))
                rows.Add(Row(date, DemoCategories.Tax, 0.07 * basis * (1 + 0.02 * s.Normal()),
                    string.Create(CultureInfo.InvariantCulture, $"KDV ve SGK ödemesi {year}-{month:D2}")));

            // Provisional corporate tax on the 17th of Feb, May, Aug and Nov, based on the quarter before.
            if (month is 2 or 5 or 8 or 11)
            {
                var quarter = SalesOf(thisMonth.AddMonths(-1)) + SalesOf(thisMonth.AddMonths(-2)) + SalesOf(thisMonth.AddMonths(-3));
                var provisional = PaymentDate(year, month, 17);
                if (quarter > 0 && InRange(provisional))
                    rows.Add(Row(provisional, DemoCategories.Tax, 0.035 * quarter,
                        string.Create(CultureInfo.InvariantCulture, $"Geçici vergi ödemesi {year}-{month:D2}")));
            }
        }
    }

    private void AddSpikes(List<PlannedTransaction> rows, List<AnomalyPlan> plans)
    {
        var s = Stream(98);
        foreach (var plan in plans.Where(p => p.Type == AnomalyType.Spike))
        {
            int? customer = plan.Category == DemoCategories.Sales ? s.NextInt(1, Customers.Length + 1) : null;
            var (median, description) = plan.Category switch
            {
                DemoCategories.Sales => (SalesMedian, SalesDescription(customer!.Value)),
                DemoCategories.RawMaterial => (RawMaterialMedian, "Hammadde alımı - Tedarikçi " + s.NextInt(1, 9).ToString("D2", CultureInfo.InvariantCulture)),
                _ => (GeneralMedian, "Genel gider"),
            };

            // A spike is one unusually large transaction on an otherwise ordinary day.
            var amount = median * Growth(plan.Date, options.AnnualGrowth) * plan.Magnitude;
            rows.Add(Row(plan.Date, plan.Category, amount, description, plan.Id) with { Customer = customer });
        }
    }

    private List<AnomalyLabel> BuildLabels(List<AnomalyPlan> plans)
    {
        static string Fmt(double v) => v.ToString("0.0#", CultureInfo.InvariantCulture);

        return plans.Select(p => p.Type switch
        {
            AnomalyType.Spike => new AnomalyLabel(p.Id, p.Type, p.Category, p.Date, p.Date, p.Magnitude,
                $"{p.Category}: tek günlük olağandışı büyük işlem (tipik tutarın yaklaşık {Fmt(p.Magnitude)} katı)."),
            AnomalyType.LevelShift => new AnomalyLabel(p.Id, p.Type, p.Category, p.Date, _end, p.Magnitude,
                $"{p.Category}: tutar düzeyi bu tarihten itibaren kalıcı olarak {Fmt(p.Magnitude)} kat arttı (tedarikçi fiyat artışı)."),
            AnomalyType.DuplicatePayment => new AnomalyLabel(p.Id, p.Type, p.Category, p.Date, p.Date, p.Magnitude,
                $"{p.Category}: aynı gün aynı tutarlı ödeme iki kez kaydedildi (mükerrer ödeme)."),
            _ => new AnomalyLabel(p.Id, p.Type, p.Category, p.Date, p.Date, p.Magnitude,
                $"{p.Category}: normalde sabit olan kalemde aylık tutarın yaklaşık {Fmt(p.Magnitude)} katı fatura."),
        }).ToList();
    }

    // ---- helpers ----

    private static decimal Round2(double value) => Math.Round((decimal)value, 2, MidpointRounding.AwayFromZero);

    private static PlannedTransaction Row(DateOnly date, string category, double amount, string description, string? anomalyId = null) =>
        new(date, category, Round2(amount), CurrencyCode.TRY, description, anomalyId);
}
