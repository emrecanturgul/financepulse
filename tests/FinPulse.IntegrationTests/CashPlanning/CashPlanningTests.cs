using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FinPulse.IntegrationTests.Infrastructure;
using static FinPulse.IntegrationTests.Infrastructure.AuthApi;

namespace FinPulse.IntegrationTests.CashPlanning;

public sealed class CashPlanningTests(ApiFactory factory)
{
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

    private async Task<Guid> PlanAsync(string token, Guid categoryId, string description, string frequency, string startDate, string? endDate = null, decimal amount = 1000m)
    {
        using var response = await Send(HttpMethod.Post, "/api/planned-cash-flows", token,
            new { categoryId, description, amount, currency = "TRY", frequency, startDate, endDate });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await Json(response)).GetProperty("id").GetGuid();
    }

    // ---------- Cash position ----------

    [Fact]
    public async Task Cash_position_is_empty_until_set_and_then_round_trips()
    {
        var manager = await RegisterAsync(_client);

        using var empty = await Send(HttpMethod.Get, "/api/companies/me/cash-position", manager.AccessToken);
        var before = await Json(empty);
        Assert.Equal(JsonValueKind.Null, before.GetProperty("openingBalance").ValueKind);
        Assert.Equal(0m, before.GetProperty("minimumCashBuffer").GetDecimal());

        using var put = await Send(HttpMethod.Put, "/api/companies/me/cash-position", manager.AccessToken,
            new { openingBalance = -25_000.5m, openingBalanceDate = "2025-12-31", minimumCashBuffer = 100_000m });
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);

        using var read = await Send(HttpMethod.Get, "/api/companies/me/cash-position", manager.AccessToken);
        var after = await Json(read);
        Assert.Equal(-25_000.5m, after.GetProperty("openingBalance").GetDecimal());
        Assert.Equal("2025-12-31", after.GetProperty("openingBalanceDate").GetString());
        Assert.Equal(100_000m, after.GetProperty("minimumCashBuffer").GetDecimal());
    }

    [Theory]
    [InlineData(0, "2999-01-01", 0, "OpeningBalanceDate")]
    [InlineData(0, "2025-01-01", -1, "MinimumCashBuffer")]
    [InlineData(10.555, "2025-01-01", 0, "OpeningBalance")]
    public async Task Invalid_cash_position_returns_400(decimal balance, string date, decimal buffer, string field)
    {
        var manager = await RegisterAsync(_client);

        using var response = await Send(HttpMethod.Put, "/api/companies/me/cash-position", manager.AccessToken,
            new { openingBalance = balance, openingBalanceDate = date, minimumCashBuffer = buffer });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await Json(response)).GetProperty("errors").TryGetProperty(field, out _));
    }

    [Fact]
    public async Task Viewer_reads_but_cannot_change_the_cash_position()
    {
        var manager = await RegisterAsync(_client);
        var viewer = await CreateMemberAsync(_client, manager, "Viewer");

        using var get = await Send(HttpMethod.Get, "/api/companies/me/cash-position", viewer.AccessToken);
        using var put = await Send(HttpMethod.Put, "/api/companies/me/cash-position", viewer.AccessToken,
            new { openingBalance = 1m, openingBalanceDate = "2025-01-01", minimumCashBuffer = 0m });

        Assert.Equal(HttpStatusCode.OK, get.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, put.StatusCode);
    }

    // ---------- Planned cash flows ----------

    [Fact]
    public async Task Planned_items_are_listed_with_their_category_and_direction()
    {
        var manager = await RegisterAsync(_client);
        var salary = await CategoryAsync(manager.AccessToken, "Personel");
        var sales = await CategoryAsync(manager.AccessToken, "Satış", "Income");
        await PlanAsync(manager.AccessToken, salary, "Maaşlar", "Monthly", "2026-01-31");
        await PlanAsync(manager.AccessToken, sales, "Büyük müşteri çeki", "Once", "2026-02-15");

        using var list = await Send(HttpMethod.Get, "/api/planned-cash-flows", manager.AccessToken);
        var items = (await Json(list)).EnumerateArray().ToArray();

        Assert.Equal(2, items.Length);
        Assert.Equal("Maaşlar", items[0].GetProperty("description").GetString());
        Assert.Equal("Expense", items[0].GetProperty("type").GetString());
        Assert.Equal("Monthly", items[0].GetProperty("frequency").GetString());
        Assert.Equal("Income", items[1].GetProperty("type").GetString());
    }

    [Fact]
    public async Task Upcoming_expands_recurrences_inside_the_window_in_date_order()
    {
        var manager = await RegisterAsync(_client);
        var category = await CategoryAsync(manager.AccessToken, "Giderler");
        await PlanAsync(manager.AccessToken, category, "Maaşlar", "Monthly", "2026-01-31");
        await PlanAsync(manager.AccessToken, category, "Haftalık nakliye", "Weekly", "2026-02-02", "2026-02-16");
        await PlanAsync(manager.AccessToken, category, "Tek çek", "Once", "2026-02-20");

        using var response = await Send(HttpMethod.Get, "/api/planned-cash-flows/upcoming?from=2026-02-01&to=2026-03-31", manager.AccessToken);
        var dates = (await Json(response)).EnumerateArray()
            .Select(i => $"{i.GetProperty("date").GetString()} {i.GetProperty("description").GetString()}").ToArray();

        Assert.Equal(new[]
        {
            "2026-02-02 Haftalık nakliye",
            "2026-02-09 Haftalık nakliye",
            "2026-02-16 Haftalık nakliye",
            "2026-02-20 Tek çek",
            "2026-02-28 Maaşlar", // the 31st falls back to the last day of February
            "2026-03-31 Maaşlar",
        }, dates);
    }

    [Theory]
    [InlineData("Once", "2026-01-01", "2026-02-01", "EndDate")]
    [InlineData("Monthly", "2026-02-01", "2026-01-01", "EndDate")]
    public async Task Invalid_planned_item_returns_400(string frequency, string start, string end, string field)
    {
        var manager = await RegisterAsync(_client);
        var category = await CategoryAsync(manager.AccessToken, "Kira");

        using var response = await Send(HttpMethod.Post, "/api/planned-cash-flows", manager.AccessToken,
            new { categoryId = category, description = "X", amount = 1m, currency = "TRY", frequency, startDate = start, endDate = end });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await Json(response)).GetProperty("errors").TryGetProperty(field, out _));
    }

    [Fact]
    public async Task Upcoming_window_longer_than_a_year_returns_400()
    {
        var manager = await RegisterAsync(_client);

        using var response = await Send(HttpMethod.Get, "/api/planned-cash-flows/upcoming?from=2026-01-01&to=2027-06-01", manager.AccessToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Another_company_cannot_see_use_or_delete_planned_items()
    {
        var owner = await RegisterAsync(_client);
        var intruder = await RegisterAsync(_client);
        var category = await CategoryAsync(owner.AccessToken, "Kira");
        var id = await PlanAsync(owner.AccessToken, category, "Kira", "Monthly", "2026-01-01");

        using var list = await Send(HttpMethod.Get, "/api/planned-cash-flows", intruder.AccessToken);
        using var upcoming = await Send(HttpMethod.Get, "/api/planned-cash-flows/upcoming?from=2026-01-01&to=2026-06-30", intruder.AccessToken);
        using var delete = await Send(HttpMethod.Delete, $"/api/planned-cash-flows/{id}", intruder.AccessToken);
        using var foreignCategory = await Send(HttpMethod.Post, "/api/planned-cash-flows", intruder.AccessToken,
            new { categoryId = category, description = "X", amount = 1m, currency = "TRY", frequency = "Once", startDate = "2026-01-01" });

        Assert.Empty((await Json(list)).EnumerateArray());
        Assert.Empty((await Json(upcoming)).EnumerateArray());
        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, foreignCategory.StatusCode);
    }

    [Fact]
    public async Task Viewer_cannot_create_or_delete_and_manager_deletes()
    {
        var manager = await RegisterAsync(_client);
        var category = await CategoryAsync(manager.AccessToken, "Kira");
        var id = await PlanAsync(manager.AccessToken, category, "Kira", "Monthly", "2026-01-01");
        var viewer = await CreateMemberAsync(_client, manager, "Viewer");

        using var create = await Send(HttpMethod.Post, "/api/planned-cash-flows", viewer.AccessToken,
            new { categoryId = category, description = "X", amount = 1m, currency = "TRY", frequency = "Once", startDate = "2026-01-01" });
        using var viewerDelete = await Send(HttpMethod.Delete, $"/api/planned-cash-flows/{id}", viewer.AccessToken);
        using var managerDelete = await Send(HttpMethod.Delete, $"/api/planned-cash-flows/{id}", manager.AccessToken);

        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, viewerDelete.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, managerDelete.StatusCode);
    }
}
