using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FinPulse.Domain.Entities;
using FinPulse.Domain.ValueObjects;
using FinPulse.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using static FinPulse.IntegrationTests.Infrastructure.AuthApi;

namespace FinPulse.IntegrationTests.Transactions;

public sealed class TransactionTests(ApiFactory factory)
{
    // An unusual Monday, so no other test ever stores a rate on it.
    private static readonly DateOnly RateDate = new(2019, 3, 4);
    private const decimal Selling = 35.5m;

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

    private async Task<JsonElement> CreateAsync(string token, Guid categoryId, string date, decimal amount, string currency = "TRY", string? description = null)
    {
        using var response = await Send(HttpMethod.Post, "/api/transactions", token, new { categoryId, date, amount, currency, description });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await Json(response);
    }

    private Task EnsureUsdRateAsync() => factory.WithDbAsync(async db =>
    {
        if (!await db.ExchangeRates.AnyAsync(r => r.Currency == CurrencyCode.USD && r.Date == RateDate))
        {
            db.ExchangeRates.Add(new ExchangeRate(CurrencyCode.USD, RateDate, 35.1m, Selling, "Test"));
            await db.SaveChangesAsync();
        }
        return 0;
    });

    [Fact]
    public async Task Try_transaction_has_no_rate_and_the_same_try_amount()
    {
        var manager = await RegisterAsync(_client);
        var category = await CategoryAsync(manager.AccessToken, "Satış", "Income");

        var created = await CreateAsync(manager.AccessToken, category, "2025-05-05", 1234.56m, description: "Fatura 42");

        Assert.Equal(1234.56m, created.GetProperty("amountTry").GetDecimal());
        Assert.Equal(JsonValueKind.Null, created.GetProperty("exchangeRateUsed").ValueKind);
        Assert.Equal("Satış", created.GetProperty("categoryName").GetString());
        Assert.Equal("Income", created.GetProperty("type").GetString());
    }

    [Fact]
    public async Task Usd_transaction_uses_the_selling_rate_on_or_before_its_date()
    {
        await EnsureUsdRateAsync();
        var manager = await RegisterAsync(_client);
        var category = await CategoryAsync(manager.AccessToken, "İthalat");

        // Two days after the stored rate: no rate on that day, so the last earlier one applies.
        var created = await CreateAsync(manager.AccessToken, category, RateDate.AddDays(2).ToString("yyyy-MM-dd"), 100m, "USD");

        Assert.Equal(Selling, created.GetProperty("exchangeRateUsed").GetDecimal());
        Assert.Equal(100m * Selling, created.GetProperty("amountTry").GetDecimal());
    }

    [Fact]
    public async Task Foreign_currency_without_any_earlier_rate_returns_409()
    {
        var manager = await RegisterAsync(_client);
        var category = await CategoryAsync(manager.AccessToken, "Dış Alım");

        using var response = await Send(HttpMethod.Post, "/api/transactions", manager.AccessToken,
            new { categoryId = category, date = "2001-01-02", amount = 10m, currency = "EUR" });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Theory]
    [InlineData(10.555, "2025-01-02", "Amount")]
    [InlineData(0, "2025-01-02", "Amount")]
    [InlineData(10, "2999-01-01", "Date")]
    public async Task Invalid_transaction_returns_400_with_field_error(decimal amount, string date, string field)
    {
        var manager = await RegisterAsync(_client);
        var category = await CategoryAsync(manager.AccessToken, "Genel");

        using var response = await Send(HttpMethod.Post, "/api/transactions", manager.AccessToken,
            new { categoryId = category, date, amount, currency = "TRY" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await Json(response)).GetProperty("errors").TryGetProperty(field, out _));
    }

    [Fact]
    public async Task Paging_returns_the_requested_slice_and_the_total()
    {
        var manager = await RegisterAsync(_client);
        var category = await CategoryAsync(manager.AccessToken, "Kira");
        for (var day = 1; day <= 5; day++)
            await CreateAsync(manager.AccessToken, category, $"2025-03-0{day}", 100m * day);

        using var first = await Send(HttpMethod.Get, "/api/transactions?pageSize=2&page=1", manager.AccessToken);
        using var last = await Send(HttpMethod.Get, "/api/transactions?pageSize=2&page=3", manager.AccessToken);
        var firstPage = await Json(first);
        var lastPage = await Json(last);

        Assert.Equal(5, firstPage.GetProperty("totalCount").GetInt32());
        Assert.Equal(2, firstPage.GetProperty("items").GetArrayLength());
        // Default sort is newest first.
        Assert.Equal("2025-03-05", firstPage.GetProperty("items")[0].GetProperty("date").GetString());
        Assert.Equal(1, lastPage.GetProperty("items").GetArrayLength());
        Assert.Equal("2025-03-01", lastPage.GetProperty("items")[0].GetProperty("date").GetString());
    }

    [Fact]
    public async Task Filters_and_sorting_narrow_the_list()
    {
        var manager = await RegisterAsync(_client);
        var income = await CategoryAsync(manager.AccessToken, "Satış", "Income");
        var expense = await CategoryAsync(manager.AccessToken, "Enerji");
        await CreateAsync(manager.AccessToken, income, "2025-02-03", 500m, description: "Müşteri ACME ödemesi");
        await CreateAsync(manager.AccessToken, income, "2025-02-10", 900m);
        await CreateAsync(manager.AccessToken, expense, "2025-02-04", 300m, description: "Elektrik faturası");

        async Task<JsonElement> Get(string query)
        {
            using var response = await Send(HttpMethod.Get, "/api/transactions?" + query, manager.AccessToken);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return await Json(response);
        }

        Assert.Equal(2, (await Get("type=Income")).GetProperty("totalCount").GetInt32());
        Assert.Equal(1, (await Get($"categoryId={expense}")).GetProperty("totalCount").GetInt32());
        Assert.Equal(2, (await Get("from=2025-02-04&to=2025-02-10")).GetProperty("totalCount").GetInt32());
        Assert.Equal(1, (await Get("search=acme")).GetProperty("totalCount").GetInt32());
        Assert.Equal(0, (await Get("currency=USD")).GetProperty("totalCount").GetInt32());
        Assert.Equal(900m, (await Get("sort=-amount")).GetProperty("items")[0].GetProperty("amount").GetDecimal());
        Assert.Equal(300m, (await Get("sort=amount")).GetProperty("items")[0].GetProperty("amount").GetDecimal());
    }

    [Theory]
    [InlineData("sort=name")]
    [InlineData("pageSize=500")]
    [InlineData("page=0")]
    [InlineData("from=2025-02-10&to=2025-02-01")]
    public async Task Invalid_list_parameters_return_400(string query)
    {
        var manager = await RegisterAsync(_client);

        using var response = await Send(HttpMethod.Get, "/api/transactions?" + query, manager.AccessToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Another_company_never_sees_or_deletes_the_transactions()
    {
        var owner = await RegisterAsync(_client);
        var intruder = await RegisterAsync(_client);
        var category = await CategoryAsync(owner.AccessToken, "Satış", "Income");
        var id = (await CreateAsync(owner.AccessToken, category, "2025-04-01", 777m)).GetProperty("id").GetGuid();

        using var list = await Send(HttpMethod.Get, "/api/transactions", intruder.AccessToken);
        using var get = await Send(HttpMethod.Get, $"/api/transactions/{id}", intruder.AccessToken);
        using var delete = await Send(HttpMethod.Delete, $"/api/transactions/{id}", intruder.AccessToken);
        using var createWithForeignCategory = await Send(HttpMethod.Post, "/api/transactions", intruder.AccessToken,
            new { categoryId = category, date = "2025-04-01", amount = 1m, currency = "TRY" });

        Assert.Equal(0, (await Json(list)).GetProperty("totalCount").GetInt32());
        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, createWithForeignCategory.StatusCode);
    }

    [Fact]
    public async Task Viewer_reads_but_cannot_create_or_delete()
    {
        var manager = await RegisterAsync(_client);
        var category = await CategoryAsync(manager.AccessToken, "Satış", "Income");
        var id = (await CreateAsync(manager.AccessToken, category, "2025-04-01", 50m)).GetProperty("id").GetGuid();
        var viewer = await CreateMemberAsync(_client, manager, "Viewer");

        using var get = await Send(HttpMethod.Get, $"/api/transactions/{id}", viewer.AccessToken);
        using var create = await Send(HttpMethod.Post, "/api/transactions", viewer.AccessToken,
            new { categoryId = category, date = "2025-04-01", amount = 1m, currency = "TRY" });
        using var delete = await Send(HttpMethod.Delete, $"/api/transactions/{id}", viewer.AccessToken);

        Assert.Equal(HttpStatusCode.OK, get.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, delete.StatusCode);
    }

    [Fact]
    public async Task Deleted_transaction_is_gone()
    {
        var manager = await RegisterAsync(_client);
        var category = await CategoryAsync(manager.AccessToken, "Kira");
        var id = (await CreateAsync(manager.AccessToken, category, "2025-04-01", 10m)).GetProperty("id").GetGuid();

        using var delete = await Send(HttpMethod.Delete, $"/api/transactions/{id}", manager.AccessToken);
        using var get = await Send(HttpMethod.Get, $"/api/transactions/{id}", manager.AccessToken);

        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
    }
}
