using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FinPulse.IntegrationTests.Infrastructure;
using static FinPulse.IntegrationTests.Infrastructure.AuthApi;

namespace FinPulse.IntegrationTests.Security;

// Findings from the third security review (cash position, planned flows, budgets, counterparties, invoices).
// A skipped test is a confirmed finding that still fails; the fix turns it green, then the Skip goes.
public sealed class ThirdReviewFindingTests(ApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateApiClient();

    private Task<HttpResponseMessage> Send(HttpMethod method, string url, string token, object? body = null) =>
        _client.SendAsync(Request(method, url, body, token));

    private async Task<Guid> CategoryAsync(string token)
    {
        using var response = await Send(HttpMethod.Post, "/api/categories", token, new { name = "Kira", type = "Expense" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    [Fact(Skip = "S-8: DeleteCategory checks only transactions; the Restrict FK from budgets turns the delete into a 500")]
    public async Task S8_category_with_a_budget_cannot_be_deleted_and_says_why()
    {
        var manager = await RegisterAsync(_client);
        var category = await CategoryAsync(manager.AccessToken);
        using (var put = await Send(HttpMethod.Put, "/api/budgets", manager.AccessToken, new { categoryId = category, month = "2025-05", amount = 10m }))
            Assert.Equal(HttpStatusCode.OK, put.StatusCode);

        using var delete = await Send(HttpMethod.Delete, $"/api/categories/{category}", manager.AccessToken);

        Assert.Equal(HttpStatusCode.Conflict, delete.StatusCode);
    }

    [Fact(Skip = "S-8: DeleteCategory checks only transactions; the Restrict FK from planned flows turns the delete into a 500")]
    public async Task S8_category_with_a_planned_item_cannot_be_deleted_and_says_why()
    {
        var manager = await RegisterAsync(_client);
        var category = await CategoryAsync(manager.AccessToken);
        using (var post = await Send(HttpMethod.Post, "/api/planned-cash-flows", manager.AccessToken,
            new { categoryId = category, description = "Kira", amount = 1m, currency = "TRY", frequency = "Monthly", startDate = "2026-01-01" }))
            Assert.Equal(HttpStatusCode.Created, post.StatusCode);

        using var delete = await Send(HttpMethod.Delete, $"/api/categories/{category}", manager.AccessToken);

        Assert.Equal(HttpStatusCode.Conflict, delete.StatusCode);
    }

    // "0001-01" parses to DateOnly.MinValue, which the Budget entity treats as "missing" and throws on.
    [Fact(Skip = "S-9: month 0001-01 passes the validator, then the Budget constructor rejects DateOnly.MinValue with a 500")]
    public async Task S9_budget_for_month_0001_01_is_400_not_500()
    {
        var manager = await RegisterAsync(_client);
        var category = await CategoryAsync(manager.AccessToken);

        using var response = await Send(HttpMethod.Put, "/api/budgets", manager.AccessToken, new { categoryId = category, month = "0001-01", amount = 10m });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // The handler computes month + 1, which does not exist after 9999-12.
    [Fact(Skip = "S-9: usage computes month.AddMonths(1), which throws after 9999-12")]
    public async Task S9_budget_usage_for_month_9999_12_is_not_500()
    {
        var manager = await RegisterAsync(_client);

        using var response = await Send(HttpMethod.Get, "/api/budgets/usage?month=9999-12", manager.AccessToken);

        Assert.NotEqual(HttpStatusCode.InternalServerError, response.StatusCode);
    }

    // A lone "from" gets "+ 90 days", which overflows DateOnly near its maximum.
    [Fact(Skip = "S-9: a lone from gets AddDays(90), which throws near DateOnly.MaxValue")]
    public async Task S9_upcoming_from_the_last_representable_day_is_not_500()
    {
        var manager = await RegisterAsync(_client);

        using var response = await Send(HttpMethod.Get, "/api/planned-cash-flows/upcoming?from=9999-12-31", manager.AccessToken);

        Assert.NotEqual(HttpStatusCode.InternalServerError, response.StatusCode);
    }

    // Expanding a weekly item computes the occurrence after the window's last day, which can be past 9999-12-31.
    [Fact(Skip = "S-9: OccurrencesBetween computes the occurrence after the window, past DateOnly.MaxValue")]
    public async Task S9_weekly_item_at_the_end_of_the_calendar_does_not_break_upcoming()
    {
        var manager = await RegisterAsync(_client);
        var category = await CategoryAsync(manager.AccessToken);
        using (var post = await Send(HttpMethod.Post, "/api/planned-cash-flows", manager.AccessToken,
            new { categoryId = category, description = "Son", amount = 1m, currency = "TRY", frequency = "Weekly", startDate = "9999-12-28" }))
        {
            // A start-date range (the S-11 fix) closes this at the input, which is just as good.
            if (post.StatusCode == HttpStatusCode.BadRequest)
                return;
            Assert.Equal(HttpStatusCode.Created, post.StatusCode);
        }

        using var response = await Send(HttpMethod.Get, "/api/planned-cash-flows/upcoming?from=9999-10-01&to=9999-12-31", manager.AccessToken);

        Assert.NotEqual(HttpStatusCode.InternalServerError, response.StatusCode);
    }

    // (page - 1) * pageSize is int arithmetic: page = int.MaxValue wraps to a negative OFFSET that PostgreSQL rejects.
    [Theory(Skip = "S-10: (page - 1) * pageSize overflows int; PostgreSQL rejects the negative OFFSET with a 500")]
    [InlineData("/api/invoices?page=2147483647&pageSize=200")]
    [InlineData("/api/transactions?page=2147483647&pageSize=200")]
    public async Task S10_huge_page_number_is_not_500(string url)
    {
        var manager = await RegisterAsync(_client);

        using var response = await Send(HttpMethod.Get, url, manager.AccessToken);

        Assert.NotEqual(HttpStatusCode.InternalServerError, response.StatusCode);
    }

    // Expansion walks every occurrence from the start date, so a weekly item dated in year 1 costs ~520k steps per
    // request; thousands of them make /upcoming a CPU sink. A plausible start-date range is the cheapest guard.
    [Theory(Skip = "S-11: StartDate has no range, so one company can make /upcoming expand millions of dates per request")]
    [InlineData("0001-01-02")]
    [InlineData("1900-01-01")]
    [InlineData("2200-01-01")]
    public async Task S11_planned_item_with_an_implausible_start_date_is_400(string startDate)
    {
        var manager = await RegisterAsync(_client);
        var category = await CategoryAsync(manager.AccessToken);

        using var response = await Send(HttpMethod.Post, "/api/planned-cash-flows", manager.AccessToken,
            new { categoryId = category, description = "Eski", amount = 1m, currency = "TRY", frequency = "Weekly", startDate });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
