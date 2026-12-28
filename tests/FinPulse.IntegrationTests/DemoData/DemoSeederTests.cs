using System.Net;
using System.Text.Json;
using FinPulse.Application.Abstractions.Authentication;
using FinPulse.DemoData.Generation;
using FinPulse.DemoData.Seeding;
using FinPulse.Domain.Enums;
using FinPulse.Domain.ValueObjects;
using FinPulse.Infrastructure.Persistence;
using FinPulse.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static FinPulse.IntegrationTests.Infrastructure.AuthApi;

namespace FinPulse.IntegrationTests.DemoData;

public sealed class DemoSeederTests(ApiFactory factory) : IAsyncLifetime
{
    // One year (the generator's minimum) keeps each seed to a few hundred rows.
    private static readonly DemoDataOptions Period = new() { Start = new DateOnly(2025, 1, 1), End = new DateOnly(2025, 12, 31) };
    private const decimal FallbackRate = 35.00m;

    private readonly string _labelsPath = Path.Combine(Path.GetTempPath(), "finpulse-tests", $"labels-{Guid.NewGuid():N}.json");

    public async ValueTask InitializeAsync()
    {
        await DemoDb.DeleteAsync(factory);
        await RatesDb.ClearAsync(factory);
    }

    public async ValueTask DisposeAsync()
    {
        await DemoDb.DeleteAsync(factory);
        await RatesDb.ClearAsync(factory);
        File.Delete(_labelsPath);
    }

    // A fresh scope per run, like the console app: a refused run must not leave tracked entities behind.
    private async Task<SeedResult> SeedAsync(bool replace = false)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var seeder = new DemoSeeder(
            scope.ServiceProvider.GetRequiredService<AppDbContext>(),
            scope.ServiceProvider.GetRequiredService<IPasswordHasher>());
        return await seeder.SeedAsync(new SeedSettings(Period, FallbackRate, replace), CancellationToken.None);
    }

    private Task<int> CountAsync<T>(Func<AppDbContext, IQueryable<T>> query) =>
        factory.WithDbAsync(db => query(db).CountAsync());

    [Fact]
    public async Task First_run_creates_the_demo_company_with_all_generated_rows()
    {
        var expected = new DemoDataGenerator(Period).Generate();

        var result = await SeedAsync();

        var id = result.CompanyId;
        Assert.Equal(1, await CountAsync(db => db.Companies.Where(c => c.Id == id && c.Name == DemoSeeder.CompanyName)));
        Assert.Equal(expected.Transactions.Count, await CountAsync(db => db.Transactions.Where(t => t.CompanyId == id)));
        Assert.Equal(8, await CountAsync(db => db.Categories.Where(c => c.CompanyId == id)));
        Assert.Equal(3, await CountAsync(db => db.FxPositions.Where(p => p.CompanyId == id)));
        Assert.Equal(expected.Transactions.Count, result.TransactionCount);
        Assert.Equal(7, result.Labels.Count);
    }

    [Fact]
    public async Task First_run_stores_plans_budgets_and_the_cash_position()
    {
        var expected = new DemoDataGenerator(Period).Generate();

        var result = await SeedAsync();

        var id = result.CompanyId;
        Assert.Equal(expected.PlannedFlows.Count, await CountAsync(db => db.PlannedCashFlows.Where(p => p.CompanyId == id)));
        Assert.Equal(expected.Budgets.Count, await CountAsync(db => db.Budgets.Where(b => b.CompanyId == id)));
        var company = await factory.WithDbAsync(db => db.Companies.SingleAsync(c => c.Id == id));
        Assert.Equal(expected.CashPosition,
            new CashPositionSpec(company.OpeningBalance!.Value, company.OpeningBalanceDate!.Value, company.MinimumCashBuffer));
    }

    [Fact]
    public async Task First_run_stores_customers_and_their_paid_and_open_invoices()
    {
        var expected = new DemoDataGenerator(Period).Generate();

        var result = await SeedAsync();

        var id = result.CompanyId;
        Assert.Equal(12, await CountAsync(db => db.Counterparties.Where(c => c.CompanyId == id && c.Kind == CounterpartyKind.Customer)));
        Assert.Equal(expected.Invoices.Count(i => i.PaidDate is null), await CountAsync(db => db.Invoices.Where(i => i.CompanyId == id && i.PaidDate == null)));
        // Money collected on invoices must equal the sales income, otherwise the two screens contradict each other.
        var collected = await factory.WithDbAsync(db => db.Invoices.Where(i => i.CompanyId == id && i.PaidDate != null).SumAsync(i => i.Amount.Amount));
        Assert.Equal(expected.Transactions.Where(t => t.CategoryName == DemoCategories.Sales).Sum(t => t.Amount), collected);
    }

    [Fact]
    public async Task First_run_creates_one_manager_and_one_viewer_on_the_demo_domain()
    {
        var result = await SeedAsync();

        var users = await factory.WithDbAsync(db => db.Users.Where(u => u.CompanyId == result.CompanyId)
            .Select(u => new { u.Email, u.Role }).OrderBy(u => u.Email).ToListAsync());

        Assert.Equal([("manager@finpulse.local", UserRole.Manager), ("viewer@finpulse.local", UserRole.Viewer)],
            users.Select(u => (u.Email, u.Role)));
    }

    [Fact]
    public async Task Printed_manager_password_signs_in_through_the_api()
    {
        var result = await SeedAsync();

        var session = await LoginAsync(factory.CreateApiClient(), result.ManagerEmail, result.ManagerPassword);

        Assert.Equal(result.CompanyId, session.CompanyId);
    }

    [Fact]
    public async Task Usd_rows_use_the_selling_rate_on_or_before_their_date()
    {
        await RatesDb.AddAsync(factory, RatesDb.Rate(CurrencyCode.USD, Period.Start.AddDays(-3), 30.00m));

        var result = await SeedAsync();

        var usd = await factory.WithDbAsync(db => db.Transactions
            .Where(t => t.CompanyId == result.CompanyId && t.Amount.Currency == CurrencyCode.USD)
            .Select(t => t.ExchangeRateUsed).Distinct().ToListAsync());
        Assert.Equal([30.10m], usd.Select(r => r!.Value));
        Assert.Equal(0, result.FallbackRateCount);
    }

    [Fact]
    public async Task Without_rates_usd_rows_use_the_fallback_and_are_counted()
    {
        var expected = new DemoDataGenerator(Period).Generate();

        var result = await SeedAsync();

        Assert.Equal(expected.Transactions.Count(t => t.Currency == CurrencyCode.USD), result.FallbackRateCount);
    }

    [Fact]
    public async Task Second_run_without_replace_refuses_and_changes_nothing()
    {
        var first = await SeedAsync();
        var before = await CountAsync(db => db.Transactions.Where(t => t.CompanyId == first.CompanyId));

        await Assert.ThrowsAsync<InvalidOperationException>(() => SeedAsync());

        Assert.Equal(1, await CountAsync(db => db.Companies.Where(c => c.Name == DemoSeeder.CompanyName)));
        Assert.Equal(before, await CountAsync(db => db.Transactions.Where(t => t.CompanyId == first.CompanyId)));
    }

    [Fact]
    public async Task Replace_deletes_the_old_demo_company_and_creates_a_new_one()
    {
        var first = await SeedAsync();

        var second = await SeedAsync(replace: true);

        Assert.NotEqual(first.CompanyId, second.CompanyId);
        Assert.Equal(0, await CountAsync(db => db.Companies.Where(c => c.Id == first.CompanyId)));
        Assert.Equal(0, await CountAsync(db => db.Transactions.Where(t => t.CompanyId == first.CompanyId)));
        Assert.Equal(0, await CountAsync(db => db.PlannedCashFlows.Where(p => p.CompanyId == first.CompanyId)));
        Assert.Equal(0, await CountAsync(db => db.Budgets.Where(b => b.CompanyId == first.CompanyId)));
        Assert.Equal(0, await CountAsync(db => db.Invoices.Where(i => i.CompanyId == first.CompanyId)));
        Assert.Equal(0, await CountAsync(db => db.Counterparties.Where(c => c.CompanyId == first.CompanyId)));
        Assert.Equal(second.TransactionCount, await CountAsync(db => db.Transactions.Where(t => t.CompanyId == second.CompanyId)));
        Assert.Equal(2, await CountAsync(db => db.Users.Where(u => u.CompanyId == second.CompanyId)));
    }

    [Fact]
    public async Task Replace_refuses_when_the_demo_company_has_a_user_outside_the_demo_domain()
    {
        var demo = await SeedAsync();
        var client = factory.CreateApiClient();
        var manager = await LoginAsync(client, demo.ManagerEmail, demo.ManagerPassword);
        using (var created = await PostCreateUserAsync(client, manager.AccessToken, $"gercek-{Guid.NewGuid():N}@example.com"))
            Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        await Assert.ThrowsAsync<InvalidOperationException>(() => SeedAsync(replace: true));

        Assert.Equal(3, await CountAsync(db => db.Users.Where(u => u.CompanyId == demo.CompanyId)));
        Assert.Equal(demo.TransactionCount, await CountAsync(db => db.Transactions.Where(t => t.CompanyId == demo.CompanyId)));
    }

    [Fact]
    public async Task Replace_refuses_when_the_demo_emails_belong_to_another_company()
    {
        // Someone registered the demo manager address before the first seed.
        var client = factory.CreateApiClient();
        var squatter = await RegisterAsync(client, DemoSeeder.ManagerEmail);

        await Assert.ThrowsAsync<InvalidOperationException>(() => SeedAsync(replace: true));

        Assert.Equal(1, await CountAsync(db => db.Companies.Where(c => c.Id == squatter.CompanyId)));
        Assert.Equal(0, await CountAsync(db => db.Companies.Where(c => c.Name == DemoSeeder.CompanyName)));
    }

    [Fact]
    public async Task Labels_file_lists_transaction_ids_that_exist_in_the_demo_company()
    {
        var result = await SeedAsync();

        await AnomalyLabelFile.WriteAsync(_labelsPath, new SeedSettings(Period, FallbackRate, false), result, CancellationToken.None);

        using var json = JsonDocument.Parse(await File.ReadAllTextAsync(_labelsPath));
        var root = json.RootElement;
        Assert.Equal(result.CompanyId, root.GetProperty("companyId").GetGuid());
        var anomalies = root.GetProperty("anomalies").EnumerateArray().ToList();
        Assert.Equal(7, anomalies.Count);

        var stored = await factory.WithDbAsync(db => db.Transactions.Where(t => t.CompanyId == result.CompanyId)
            .Select(t => new { t.Id, t.CategoryId }).ToDictionaryAsync(t => t.Id, t => t.CategoryId));
        var categories = await factory.WithDbAsync(db => db.Categories.Where(c => c.CompanyId == result.CompanyId)
            .ToDictionaryAsync(c => c.Id, c => c.Name));

        foreach (var anomaly in anomalies)
        {
            var ids = anomaly.GetProperty("transactionIds").EnumerateArray().Select(e => e.GetGuid()).ToList();
            var affected = anomaly.GetProperty("affectedTransactionCount").GetInt32();
            var category = anomaly.GetProperty("category").GetString();

            if (anomaly.GetProperty("type").GetString() == nameof(AnomalyType.LevelShift))
            {
                // A level shift touches hundreds of rows; the file keeps only the count.
                Assert.Empty(ids);
                Assert.True(affected > 0);
                continue;
            }

            Assert.NotEmpty(ids);
            Assert.Equal(ids.Count, affected);
            Assert.All(ids, id => Assert.Equal(category, categories[stored[id]]));
        }
    }
}

// Removes every company that carries the demo name or owns a demo address, with everything that hangs off it.
internal static class DemoDb
{
    public static Task DeleteAsync(ApiFactory factory) => factory.WithDbAsync(async db =>
    {
        var emails = new[] { DemoSeeder.ManagerEmail, DemoSeeder.ViewerEmail };
        var ids = await db.Companies.Where(c => c.Name == DemoSeeder.CompanyName)
            .Select(c => c.Id)
            .Union(db.Users.Where(u => emails.Contains(u.Email)).Select(u => u.CompanyId))
            .ToListAsync();

        await db.Transactions.Where(t => ids.Contains(t.CompanyId)).ExecuteDeleteAsync();
        await db.FxPositions.Where(p => ids.Contains(p.CompanyId)).ExecuteDeleteAsync();
        // These reference categories and counterparties with Restrict, so they go first.
        await db.Invoices.Where(i => ids.Contains(i.CompanyId)).ExecuteDeleteAsync();
        await db.Counterparties.Where(c => ids.Contains(c.CompanyId)).ExecuteDeleteAsync();
        await db.PlannedCashFlows.Where(p => ids.Contains(p.CompanyId)).ExecuteDeleteAsync();
        await db.Budgets.Where(b => ids.Contains(b.CompanyId)).ExecuteDeleteAsync();
        await db.Categories.Where(c => ids.Contains(c.CompanyId)).ExecuteDeleteAsync();
        await db.Users.Where(u => ids.Contains(u.CompanyId)).ExecuteDeleteAsync();
        return await db.Companies.Where(c => ids.Contains(c.Id)).ExecuteDeleteAsync();
    });
}
