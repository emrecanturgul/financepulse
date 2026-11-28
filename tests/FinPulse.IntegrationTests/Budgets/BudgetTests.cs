using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FinPulse.Domain.Entities;
using FinPulse.Domain.ValueObjects;
using FinPulse.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using static FinPulse.IntegrationTests.Infrastructure.AuthApi;

namespace FinPulse.IntegrationTests.Budgets;

public sealed class BudgetTests(ApiFactory factory)
{
    // An unusual Monday, so no other test ever stores a rate on it.
    private static readonly DateOnly RateDate = new(2019, 4, 8);
    private const decimal Selling = 36m;

    private readonly HttpClient _client = factory.CreateApiClient();

    private Task<HttpResponseMessage> Send(HttpMethod method, string url, string token, object? body = null) =>
        _client.SendAsync(Request(method, url, body, token));

    private static async Task<JsonElement> Json(HttpResponseMessage response) => await response.Content.ReadFromJsonAsync<JsonElement>();

    private async Task<Guid> CategoryAsync(string token, string name, string type = "Expense")
    {
        using var response = await Send(HttpMethod.Post, "/api/categories", token, new { name, type });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await Json(response)).GetProperty("id").GetGuid();
    }

    private async Task AddTransactionAsync(string token, Guid categoryId, string date, decimal amount, string currency = "TRY")
    {
        using var response = await Send(HttpMethod.Post, "/api/transactions", token, new { categoryId, date, amount, currency });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    private async Task<HttpResponseMessage> PutAsync(string token, Guid categoryId, string month, decimal amount)
    {
        var response = await Send(HttpMethod.Put, "/api/budgets", token, new { categoryId, month, amount });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return response;
    }

    private Task EnsureUsdRateAsync() => factory.WithDbAsync(async db =>
    {
        if (!await db.ExchangeRates.AnyAsync(r => r.Currency == CurrencyCode.USD && r.Date == RateDate))
        {
            db.ExchangeRates.Add(new ExchangeRate(CurrencyCode.USD, RateDate, 35.5m, Selling, "Test"));
            await db.SaveChangesAsync();
        }
        return 0;
    });

    [Fact]
    public async Task Put_creates_then_updates_the_same_budget_and_get_lists_it()
    {
        var manager = await RegisterAsync(_client);
        var category = await CategoryAsync(manager.AccessToken, "Kira");

        using var created = await PutAsync(manager.AccessToken, category, "2025-06", 1000m);
        using var updated = await PutAsync(manager.AccessToken, category, "2025-06", 1500.5m);
        using var list = await Send(HttpMethod.Get, "/api/budgets?month=2025-06", manager.AccessToken);
        using var otherMonth = await Send(HttpMethod.Get, "/api/budgets?month=2025-07", manager.AccessToken);

        var createdBody = await Json(created);
        Assert.Equal("2025-06", createdBody.GetProperty("month").GetString());
        Assert.Equal("Kira", createdBody.GetProperty("categoryName").GetString());
        // Upsert: the second PUT changed the amount, not the row.
        Assert.Equal(createdBody.GetProperty("id").GetGuid(), (await Json(updated)).GetProperty("id").GetGuid());
        var items = await Json(list);
        Assert.Equal(1, items.GetArrayLength());
        Assert.Equal(1500.5m, items[0].GetProperty("amount").GetDecimal());
        Assert.Equal(0, (await Json(otherMonth)).GetArrayLength());
    }

    [Fact]
    public async Task Missing_month_defaults_to_the_current_month()
    {
        var manager = await RegisterAsync(_client);
        var category = await CategoryAsync(manager.AccessToken, "Enerji");
        var thisMonth = factory.Clock.GetUtcNow().ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture);
        using var put = await PutAsync(manager.AccessToken, category, thisMonth, 200m);

        using var list = await Send(HttpMethod.Get, "/api/budgets", manager.AccessToken);
        using var usage = await Send(HttpMethod.Get, "/api/budgets/usage", manager.AccessToken);

        Assert.Equal(1, (await Json(list)).GetArrayLength());
        Assert.Equal(thisMonth, (await Json(usage)).GetProperty("month").GetString());
    }

    [Fact]
    public async Task Income_category_is_rejected_with_400_on_the_category_field()
    {
        var manager = await RegisterAsync(_client);
        var income = await CategoryAsync(manager.AccessToken, "Satış", "Income");

        using var response = await Send(HttpMethod.Put, "/api/budgets", manager.AccessToken,
            new { categoryId = income, month = "2025-06", amount = 100m });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await Json(response)).GetProperty("errors").TryGetProperty("CategoryId", out _));
    }

    [Theory]
    [InlineData("2025-06", 0, "Amount")]
    [InlineData("2025-06", 10.555, "Amount")]
    [InlineData("2025-13", 10, "Month")]
    [InlineData("202506", 10, "Month")]
    [InlineData("2025-6", 10, "Month")]
    [InlineData("2025-06-01", 10, "Month")]
    [InlineData("", 10, "Month")]
    public async Task Invalid_budget_returns_400_with_field_error(string month, decimal amount, string field)
    {
        var manager = await RegisterAsync(_client);
        var category = await CategoryAsync(manager.AccessToken, "Genel");

        using var response = await Send(HttpMethod.Put, "/api/budgets", manager.AccessToken, new { categoryId = category, month, amount });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await Json(response)).GetProperty("errors").TryGetProperty(field, out _));
    }

    [Theory]
    [InlineData("/api/budgets?month=2025-13")]
    [InlineData("/api/budgets?month=June")]
    [InlineData("/api/budgets/usage?month=2025-6")]
    public async Task Invalid_month_query_returns_400_on_the_month_field(string url)
    {
        var manager = await RegisterAsync(_client);

        using var response = await Send(HttpMethod.Get, url, manager.AccessToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await Json(response)).GetProperty("errors").TryGetProperty("Month", out _));
    }

    [Fact]
    public async Task Usage_sums_try_amounts_per_category_for_the_month_only()
    {
        await EnsureUsdRateAsync();
        var manager = await RegisterAsync(_client);
        var rent = await CategoryAsync(manager.AccessToken, "İthalat");
        var food = await CategoryAsync(manager.AccessToken, "Yemek");
        var unbudgeted = await CategoryAsync(manager.AccessToken, "Diğer");

        await PutAsync(manager.AccessToken, rent, "2019-04", 5000m);
        await PutAsync(manager.AccessToken, food, "2019-04", 100m);
        // 100 USD at the selling rate (3600 TRY) + 400 TRY = 4000 of 5000.
        await AddTransactionAsync(manager.AccessToken, rent, "2019-04-10", 100m, "USD");
        await AddTransactionAsync(manager.AccessToken, rent, "2019-04-30", 400m);
        // Outside the month (neighbours on both sides) and in a category without a budget: must not count.
        await AddTransactionAsync(manager.AccessToken, rent, "2019-03-31", 9999m);
        await AddTransactionAsync(manager.AccessToken, rent, "2019-05-01", 9999m);
        await AddTransactionAsync(manager.AccessToken, unbudgeted, "2019-04-15", 777m);
        // Over budget: 150 of 100.
        await AddTransactionAsync(manager.AccessToken, food, "2019-04-20", 150m);

        using var response = await Send(HttpMethod.Get, "/api/budgets/usage?month=2019-04", manager.AccessToken);
        var body = await Json(response);
        var items = body.GetProperty("items");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("2019-04", body.GetProperty("month").GetString());
        Assert.Equal(5100m, body.GetProperty("totalBudget").GetDecimal());
        Assert.Equal(4150m, body.GetProperty("totalSpent").GetDecimal());
        Assert.Equal(2, items.GetArrayLength());
        // Ordered by usage descending: food (1.5) before rent (0.8).
        Assert.Equal("Yemek", items[0].GetProperty("categoryName").GetString());
        Assert.Equal(150m, items[0].GetProperty("spent").GetDecimal());
        Assert.Equal(-50m, items[0].GetProperty("remaining").GetDecimal());
        Assert.Equal(1.5m, items[0].GetProperty("usage").GetDecimal());
        Assert.Equal(4000m, items[1].GetProperty("spent").GetDecimal());
        Assert.Equal(1000m, items[1].GetProperty("remaining").GetDecimal());
        Assert.Equal(0.8m, items[1].GetProperty("usage").GetDecimal());
    }

    [Fact]
    public async Task Usage_rounds_to_four_decimals_and_a_budget_without_spending_is_zero()
    {
        var manager = await RegisterAsync(_client);
        var category = await CategoryAsync(manager.AccessToken, "Ulaşım");
        var empty = await CategoryAsync(manager.AccessToken, "Bakım");
        await PutAsync(manager.AccessToken, category, "2025-08", 300m);
        await PutAsync(manager.AccessToken, empty, "2025-08", 50m);
        await AddTransactionAsync(manager.AccessToken, category, "2025-08-05", 100m);

        using var response = await Send(HttpMethod.Get, "/api/budgets/usage?month=2025-08", manager.AccessToken);
        var items = (await Json(response)).GetProperty("items");

        Assert.Equal(0.3333m, items[0].GetProperty("usage").GetDecimal());
        Assert.Equal(0m, items[1].GetProperty("usage").GetDecimal());
        Assert.Equal(50m, items[1].GetProperty("remaining").GetDecimal());
    }

    [Fact]
    public async Task Another_company_never_sees_or_deletes_the_budgets_nor_budgets_its_categories()
    {
        var owner = await RegisterAsync(_client);
        var intruder = await RegisterAsync(_client);
        var category = await CategoryAsync(owner.AccessToken, "Kira");
        using var put = await PutAsync(owner.AccessToken, category, "2025-09", 400m);
        var id = (await Json(put)).GetProperty("id").GetGuid();
        await AddTransactionAsync(owner.AccessToken, category, "2025-09-02", 100m);

        using var list = await Send(HttpMethod.Get, "/api/budgets?month=2025-09", intruder.AccessToken);
        using var usage = await Send(HttpMethod.Get, "/api/budgets/usage?month=2025-09", intruder.AccessToken);
        using var delete = await Send(HttpMethod.Delete, $"/api/budgets/{id}", intruder.AccessToken);
        using var foreignCategory = await Send(HttpMethod.Put, "/api/budgets", intruder.AccessToken,
            new { categoryId = category, month = "2025-09", amount = 1m });

        Assert.Equal(0, (await Json(list)).GetArrayLength());
        Assert.Equal(0, (await Json(usage)).GetProperty("items").GetArrayLength());
        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, foreignCategory.StatusCode);
    }

    [Fact]
    public async Task Viewer_reads_but_cannot_change_budgets()
    {
        var manager = await RegisterAsync(_client);
        var category = await CategoryAsync(manager.AccessToken, "Kira");
        using var put = await PutAsync(manager.AccessToken, category, "2025-10", 50m);
        var id = (await Json(put)).GetProperty("id").GetGuid();
        var viewer = await CreateMemberAsync(_client, manager, "Viewer");

        using var list = await Send(HttpMethod.Get, "/api/budgets?month=2025-10", viewer.AccessToken);
        using var usage = await Send(HttpMethod.Get, "/api/budgets/usage?month=2025-10", viewer.AccessToken);
        using var upsert = await Send(HttpMethod.Put, "/api/budgets", viewer.AccessToken, new { categoryId = category, month = "2025-10", amount = 1m });
        using var delete = await Send(HttpMethod.Delete, $"/api/budgets/{id}", viewer.AccessToken);

        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        Assert.Equal(HttpStatusCode.OK, usage.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, upsert.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, delete.StatusCode);
    }

    [Fact]
    public async Task Deleted_budget_is_gone_and_a_second_delete_is_404()
    {
        var manager = await RegisterAsync(_client);
        var category = await CategoryAsync(manager.AccessToken, "Kira");
        using var put = await PutAsync(manager.AccessToken, category, "2025-11", 50m);
        var id = (await Json(put)).GetProperty("id").GetGuid();

        using var delete = await Send(HttpMethod.Delete, $"/api/budgets/{id}", manager.AccessToken);
        using var again = await Send(HttpMethod.Delete, $"/api/budgets/{id}", manager.AccessToken);
        using var list = await Send(HttpMethod.Get, "/api/budgets?month=2025-11", manager.AccessToken);

        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, again.StatusCode);
        Assert.Equal(0, (await Json(list)).GetArrayLength());
    }

    [Fact]
    public async Task Unauthenticated_requests_are_rejected()
    {
        using var response = await _client.SendAsync(Request(HttpMethod.Get, "/api/budgets/usage"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
