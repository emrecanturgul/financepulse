using FinPulse.Application.Features.Budgets;
using FinPulse.Application.Features.CashPlanning.CreatePlannedCashFlow;
using FinPulse.Application.Features.CashPlanning.GetUpcomingCashFlows;
using FinPulse.Application.Features.CashPlanning.UpdateCashPosition;
using FinPulse.Application.Features.Counterparties.GetCounterparties;
using FinPulse.Application.Features.Invoices.GetInvoices;
using FinPulse.Application.Features.Invoices.PayInvoice;
using FinPulse.Domain.Enums;
using FinPulse.Domain.ValueObjects;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace FinPulse.UnitTests.Application;

// Boundaries of the cash planning validators; "today" comes from a fixed clock one minute before midnight in Türkiye.
public sealed class CashPlanningValidatorTests : IDisposable
{
    private static readonly DateOnly Today = new(2026, 3, 10);

    private readonly ServiceProvider _provider = TestServices.Build(
        timeProvider: new ManualTimeProvider(new DateTimeOffset(2026, 3, 10, 20, 59, 0, TimeSpan.Zero)));
    private readonly IServiceScope _scope;

    public CashPlanningValidatorTests() => _scope = _provider.CreateScope();

    public void Dispose()
    {
        _scope.Dispose();
        _provider.Dispose();
    }

    private string[] InvalidFields<T>(T request) =>
        _scope.ServiceProvider.GetRequiredService<IValidator<T>>().Validate(request)
            .Errors.Select(e => e.PropertyName).Distinct().Order().ToArray();

    private static CreatePlannedCashFlowCommand ValidPlan() =>
        new(Guid.NewGuid(), "Kira", 1000m, CurrencyCode.TRY, RecurrenceFrequency.Monthly, Today, null);

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public void Cash_position_may_be_dated_today_but_not_tomorrow(int daysFromToday, bool valid)
    {
        var fields = InvalidFields(new UpdateCashPositionCommand(0m, Today.AddDays(daysFromToday), 0m));

        Assert.Equal(valid, !fields.Contains("OpeningBalanceDate"));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public void Payment_may_be_dated_today_but_not_tomorrow(int daysFromToday, bool valid)
    {
        var fields = InvalidFields(new PayInvoiceCommand(Guid.NewGuid(), Today.AddDays(daysFromToday)));

        Assert.Equal(valid, !fields.Contains("PaidDate"));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(366, true)]
    [InlineData(367, false)]
    public void Upcoming_window_is_at_most_366_days(int days, bool valid)
    {
        var errors = InvalidFields(new GetUpcomingCashFlowsQuery(Today, Today.AddDays(days)));

        Assert.Equal(valid, errors.Length == 0);
    }

    [Fact]
    public void Valid_planned_item_passes()
    {
        Assert.Empty(InvalidFields(ValidPlan()));
    }

    [Fact]
    public void Planned_item_rejects_undefined_currency_and_frequency_numbers()
    {
        var fields = InvalidFields(ValidPlan() with { Currency = (CurrencyCode)99, Frequency = 0 });

        Assert.Equal(["Currency", "Frequency"], fields);
    }

    [Theory]
    [InlineData(" ")]
    [InlineData("")]
    public void Planned_item_needs_a_visible_description(string description)
    {
        Assert.Equal(["Description"], InvalidFields(ValidPlan() with { Description = description }));
    }

    [Fact]
    public void Planned_item_without_a_start_date_is_rejected()
    {
        Assert.Equal(["StartDate"], InvalidFields(ValidPlan() with { StartDate = default }));
    }

    [Theory]
    [InlineData("OVERDUE")]
    [InlineData("Open")]
    [InlineData(null)]
    public void Invoice_status_filter_ignores_case(string? status)
    {
        Assert.Empty(InvalidFields(new GetInvoicesQuery(null, status, 1, GetInvoicesQuery.MaxPageSize)));
    }

    [Fact]
    public void Counterparty_kind_filter_rejects_an_undefined_number()
    {
        Assert.Equal(["Kind"], InvalidFields(new GetCounterpartiesQuery((CounterpartyKind)99)));
    }

    [Theory]
    [InlineData("2026-11", true)]
    [InlineData(" 2026-11", false)]
    [InlineData("2026-11 ", false)]
    [InlineData("2026-1", false)]
    [InlineData("26-11", false)]
    [InlineData("2026-00", false)]
    [InlineData(null, false)]
    public void Month_text_is_strict_yyyy_mm(string? text, bool valid)
    {
        Assert.Equal(valid, MonthText.TryParse(text, out _));
    }

    [Fact]
    public void Missing_month_resolves_to_the_first_day_of_the_current_month_in_Türkiye()
    {
        // 23:00 UTC on 30 November is already 1 December in Türkiye.
        var month = MonthText.ResolveOrCurrent(null, new ManualTimeProvider(new DateTimeOffset(2026, 11, 30, 23, 0, 0, TimeSpan.Zero)));

        Assert.Equal(new DateOnly(2026, 12, 1), month);
    }
}
