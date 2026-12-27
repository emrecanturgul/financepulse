using FinPulse.Domain.Enums;

namespace FinPulse.DemoData.Generation;

// Forward-looking part of the demo data (task 46a): what the manager already knows or has decided.
// Uses no random numbers, so adding it left every existing transaction and anomaly label unchanged.
public sealed partial class DemoDataGenerator
{
    private const int BudgetHistoryMonths = 12;
    private const int BudgetFutureMonths = 3;
    private const double BudgetMargin = 1.10;
    private const double BusinessDaysPerMonth = 21;

    // Energy and tax are left out on purpose: their amounts are not known in advance, so the forecast covers them.
    private List<PlannedFlowSpec> BuildPlannedFlows()
    {
        var growth = Growth(_end, options.AnnualGrowth);
        var payday = NextDayOfMonth(25);
        var rentDay = NextDayOfMonth(10);
        var newYearRentDay = new DateOnly(rentDay.Year + 1, 1, 10);

        return
        [
            new(DemoCategories.Payroll, "Aylık maaş ödemesi", RoundTo(PayrollBase * Growth(payday, options.AnnualGrowth), 100),
                RecurrenceFrequency.Monthly, payday, null),
            // Two rows because rent steps up every January, as it does in the generated history.
            new(DemoCategories.Rent, "Fabrika kirası", RentAmount(rentDay.Year),
                RecurrenceFrequency.Monthly, rentDay, newYearRentDay.AddDays(-1)),
            new(DemoCategories.Rent, "Fabrika kirası (yeni yıl artışlı)", RentAmount(newYearRentDay.Year),
                RecurrenceFrequency.Monthly, newYearRentDay, null),
            new(DemoCategories.General, "İşyeri sigorta poliçesi", RoundTo(180_000 * growth, 100),
                RecurrenceFrequency.Yearly, _end.AddDays(20), null),
            new(DemoCategories.General, "Makine bakım ödemesi", RoundTo(900_000 * growth, 100),
                RecurrenceFrequency.Once, _end.AddDays(45), null),
            new(DemoCategories.Sales, "Sipariş avansı tahsilatı", RoundTo(1_200_000 * growth, 100),
                RecurrenceFrequency.Once, _end.AddDays(60), null),
        ];
    }

    // Import has no budget because its TRY cost depends on the rate; tax follows sales, so a limit on it means little.
    private List<BudgetSpec> BuildBudgets(List<AnomalyPlan> plans)
    {
        var shift = plans.Single(p => p.Type == AnomalyType.LevelShift);
        var endMonth = new DateOnly(_end.Year, _end.Month, 1);
        var budgets = new List<BudgetSpec>();

        for (var i = 1 - BudgetHistoryMonths; i <= BudgetFutureMonths; i++)
        {
            var month = endMonth.AddMonths(i);
            var growth = Growth(month.AddDays(14), options.AnnualGrowth);
            // Budgets are reviewed in January, so a price rise shows up as overspending until the next year.
            var rawMaterialLevel = month.Year > shift.Date.Year ? shift.Magnitude : 1.0;

            Add(DemoCategories.Payroll, PayrollBase * growth);
            Add(DemoCategories.Rent, (double)RentAmount(month.Year));
            Add(DemoCategories.RawMaterial, rawMaterialLevel * growth
                * MonthlyMean(RawMaterialPerDay, RawMaterialMedian, RawMaterialSigma));
            Add(DemoCategories.Energy, EnergyBase * growth * EnergySeason(month.Month));
            Add(DemoCategories.General, growth * MonthlyMean(GeneralPerDay, GeneralMedian, GeneralSigma));

            void Add(string category, double expected) =>
                budgets.Add(new BudgetSpec(category, month, RoundTo(expected * BudgetMargin, 1_000)));
        }

        return budgets;
    }

    // Scaled by payroll so the starting point stays plausible for any period or growth setting.
    private CashPositionSpec BuildCashPosition()
    {
        var payroll = PayrollBase * Growth(_end, options.AnnualGrowth);
        return new CashPositionSpec(RoundTo(1.5 * payroll, 1_000), _end, RoundTo(0.5 * payroll, 1_000));
    }

    // Strictly after the period: a payment dated inside it is already a transaction.
    private DateOnly NextDayOfMonth(int day)
    {
        var date = new DateOnly(_end.Year, _end.Month, day);
        return date > _end ? date : date.AddMonths(1);
    }

    // The mean of a log-normal is above its median by exp(sigma^2 / 2).
    private static double MonthlyMean(double perDay, double median, double sigma) =>
        perDay * BusinessDaysPerMonth * median * Math.Exp(sigma * sigma / 2);

    private static decimal RoundTo(double value, int step) => (decimal)Math.Round(value / step) * step;
}
