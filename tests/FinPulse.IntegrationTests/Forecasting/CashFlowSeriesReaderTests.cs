using FinPulse.Application.Features.Forecasting;
using FinPulse.Domain.Entities;
using FinPulse.Domain.Enums;
using FinPulse.Domain.ValueObjects;
using FinPulse.IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using static FinPulse.IntegrationTests.Infrastructure.AuthApi;

namespace FinPulse.IntegrationTests.Forecasting;

public sealed class CashFlowSeriesReaderTests(ApiFactory factory)
{
    // 00:30 on Wednesday 14 January in Türkiye, while the UTC date is still the 13th.
    private static readonly DateTimeOffset Now = new(2026, 1, 13, 21, 30, 0, TimeSpan.Zero);

    private sealed class FixedTime : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private static DateOnly D(int day) => new(2026, 1, day);

    private static DailyCashFlow Flow(int day, decimal net) => new(D(day), net);

    private async Task<Guid> CompanyAsync() => (await RegisterAsync(factory.CreateApiClient())).CompanyId;

    private Task AddAsync(Guid companyId, CategoryType type, params (int Day, decimal Amount, decimal? UsdRate)[] rows) =>
        factory.WithDbAsync(async db =>
        {
            var category = new Category(companyId, $"Test {type}", type);
            db.Categories.Add(category);
            foreach (var (day, amount, usdRate) in rows)
            {
                var money = new Money(amount, usdRate is null ? CurrencyCode.TRY : CurrencyCode.USD);
                db.Transactions.Add(new Transaction(category, D(day), money, usdRate, null, Now));
            }

            return await db.SaveChangesAsync();
        });

    private Task<CashFlowSeries?> ReadAsync(Guid companyId) =>
        factory.WithDbAsync(db => new CashFlowSeriesReader(db, new FixedTime()).ReadAsync(companyId, CancellationToken.None));

    [Fact]
    public async Task Series_runs_from_the_first_transaction_to_yesterday()
    {
        var company = await CompanyAsync();
        // The 10th is a Saturday; the 14th is today and must not count yet.
        await AddAsync(company, CategoryType.Income, (5, 1_000m, null), (10, 300m, null), (14, 9_999m, null));
        await AddAsync(company, CategoryType.Expense, (5, 250.75m, null), (13, 10m, 40m));

        var series = await ReadAsync(company);

        Assert.NotNull(series);
        Assert.Equal((D(5), D(13)), (series.From, series.To));
        Assert.Equal(
            [Flow(5, 749.25m), Flow(6, 0m), Flow(7, 0m), Flow(8, 0m), Flow(9, 0m), Flow(12, 300m), Flow(13, -400m)],
            series.Days);
    }

    [Fact]
    public async Task Series_never_contains_another_companys_transactions()
    {
        var mine = await CompanyAsync();
        var other = await CompanyAsync();
        await AddAsync(mine, CategoryType.Income, (12, 100m, null));
        await AddAsync(other, CategoryType.Income, (5, 7_777m, null), (12, 7_777m, null));

        var series = await ReadAsync(mine);

        Assert.NotNull(series);
        Assert.Equal([Flow(12, 100m), Flow(13, 0m)], series.Days);
    }

    [Fact]
    public async Task There_is_no_series_before_the_first_finished_day()
    {
        var company = await CompanyAsync();
        await AddAsync(company, CategoryType.Income, (14, 500m, null));

        Assert.Null(await ReadAsync(company));
    }

    [Fact]
    public async Task Reader_is_registered()
    {
        await using var scope = factory.Services.CreateAsyncScope();

        Assert.NotNull(scope.ServiceProvider.GetRequiredService<CashFlowSeriesReader>());
    }
}
