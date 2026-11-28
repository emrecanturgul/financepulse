using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FinPulse.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using static FinPulse.IntegrationTests.Infrastructure.AuthApi;

namespace FinPulse.IntegrationTests.Security;

// Third review (cash position, planned flows, budgets, counterparties, invoices): a foreign company's 404 must also
// leave the row untouched, ids in the body must be ignored, and the answer must not reveal whether a foreign row exists.
public sealed class CashPlanningTenantTests(ApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateApiClient();

    private static string Day(int offsetFromToday) =>
        DateOnly.FromDateTime(DateTime.UtcNow).AddDays(offsetFromToday).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private Task<HttpResponseMessage> Send(HttpMethod method, string url, string token, object? body = null) =>
        _client.SendAsync(Request(method, url, body, token));

    private static async Task<JsonElement> Json(HttpResponseMessage response) => await response.Content.ReadFromJsonAsync<JsonElement>();

    private async Task<Guid> CreatedIdAsync(HttpMethod method, string url, string token, object body, HttpStatusCode expected = HttpStatusCode.Created)
    {
        using var response = await Send(method, url, token, body);
        Assert.Equal(expected, response.StatusCode);
        return (await Json(response)).GetProperty("id").GetGuid();
    }

    private Task<Guid> CategoryAsync(string token, string name = "Kira") =>
        CreatedIdAsync(HttpMethod.Post, "/api/categories", token, new { name, type = "Expense" });

    private Task<Guid> CounterpartyAsync(string token, string name = "Musteri") =>
        CreatedIdAsync(HttpMethod.Post, "/api/counterparties", token, new { name, kind = "Customer" });

    private Task<Guid> InvoiceAsync(string token, Guid counterpartyId, string number = "F-1") =>
        CreatedIdAsync(HttpMethod.Post, "/api/invoices", token,
            new { counterpartyId, number, amount = 100m, currency = "TRY", issueDate = Day(-10), dueDate = Day(10) });

    private Task<Guid> PlanAsync(string token, Guid categoryId) =>
        CreatedIdAsync(HttpMethod.Post, "/api/planned-cash-flows", token,
            new { categoryId, description = "Kira", amount = 1000m, currency = "TRY", frequency = "Monthly", startDate = "2026-01-01" });

    private async Task AddTransactionAsync(string token, Guid categoryId, string date, decimal amount)
    {
        using var response = await Send(HttpMethod.Post, "/api/transactions", token, new { categoryId, date, amount, currency = "TRY" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    // ---------- A foreign 404 changes nothing ----------

    [Fact]
    public async Task Foreign_delete_of_a_planned_item_leaves_it_in_place()
    {
        var owner = await RegisterAsync(_client);
        var intruder = await RegisterAsync(_client);
        var id = await PlanAsync(owner.AccessToken, await CategoryAsync(owner.AccessToken));

        using var delete = await Send(HttpMethod.Delete, $"/api/planned-cash-flows/{id}", intruder.AccessToken);

        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);
        Assert.True(await factory.WithDbAsync(db => db.PlannedCashFlows.AnyAsync(p => p.Id == id)));
    }

    [Fact]
    public async Task Foreign_delete_of_a_budget_leaves_it_in_place()
    {
        var owner = await RegisterAsync(_client);
        var intruder = await RegisterAsync(_client);
        var id = await CreatedIdAsync(HttpMethod.Put, "/api/budgets", owner.AccessToken,
            new { categoryId = await CategoryAsync(owner.AccessToken), month = "2025-04", amount = 10m }, HttpStatusCode.OK);

        using var delete = await Send(HttpMethod.Delete, $"/api/budgets/{id}", intruder.AccessToken);

        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);
        Assert.True(await factory.WithDbAsync(db => db.Budgets.AnyAsync(b => b.Id == id)));
    }

    [Fact]
    public async Task Foreign_delete_of_a_counterparty_leaves_it_in_place()
    {
        var owner = await RegisterAsync(_client);
        var intruder = await RegisterAsync(_client);
        var id = await CounterpartyAsync(owner.AccessToken);

        using var delete = await Send(HttpMethod.Delete, $"/api/counterparties/{id}", intruder.AccessToken);

        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);
        Assert.True(await factory.WithDbAsync(db => db.Counterparties.AnyAsync(c => c.Id == id)));
    }

    [Fact]
    public async Task Foreign_pay_leaves_the_invoice_unpaid()
    {
        var owner = await RegisterAsync(_client);
        var intruder = await RegisterAsync(_client);
        var id = await InvoiceAsync(owner.AccessToken, await CounterpartyAsync(owner.AccessToken));

        using var pay = await Send(HttpMethod.Post, $"/api/invoices/{id}/pay", intruder.AccessToken, new { paidDate = Day(0) });

        Assert.Equal(HttpStatusCode.NotFound, pay.StatusCode);
        Assert.Null(await factory.WithDbAsync(db => db.Invoices.Where(i => i.Id == id).Select(i => i.PaidDate).SingleAsync()));
    }

    [Fact]
    public async Task Foreign_delete_of_an_invoice_leaves_it_in_place()
    {
        var owner = await RegisterAsync(_client);
        var intruder = await RegisterAsync(_client);
        var id = await InvoiceAsync(owner.AccessToken, await CounterpartyAsync(owner.AccessToken));

        using var delete = await Send(HttpMethod.Delete, $"/api/invoices/{id}", intruder.AccessToken);

        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);
        Assert.True(await factory.WithDbAsync(db => db.Invoices.AnyAsync(i => i.Id == id)));
    }

    // ---------- No existence oracle: foreign rows are 404 before any 409 ----------

    [Fact]
    public async Task Foreign_counterparty_with_a_taken_invoice_number_is_404_not_409()
    {
        var owner = await RegisterAsync(_client);
        var intruder = await RegisterAsync(_client);
        var counterparty = await CounterpartyAsync(owner.AccessToken);
        await InvoiceAsync(owner.AccessToken, counterparty, "GIZLI-1");

        // A 409 here would confirm to the intruder that the owner has invoice GIZLI-1.
        using var response = await Send(HttpMethod.Post, "/api/invoices", intruder.AccessToken,
            new { counterpartyId = counterparty, number = "GIZLI-1", amount = 1m, currency = "TRY", issueDate = Day(-1), dueDate = Day(1) });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Foreign_counterparty_that_has_invoices_is_404_on_delete_not_409()
    {
        var owner = await RegisterAsync(_client);
        var intruder = await RegisterAsync(_client);
        var counterparty = await CounterpartyAsync(owner.AccessToken);
        await InvoiceAsync(owner.AccessToken, counterparty);

        using var delete = await Send(HttpMethod.Delete, $"/api/counterparties/{counterparty}", intruder.AccessToken);

        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);
    }

    [Fact]
    public async Task Paid_foreign_invoice_is_404_on_pay_not_409()
    {
        var owner = await RegisterAsync(_client);
        var intruder = await RegisterAsync(_client);
        var id = await InvoiceAsync(owner.AccessToken, await CounterpartyAsync(owner.AccessToken));
        using (var paid = await Send(HttpMethod.Post, $"/api/invoices/{id}/pay", owner.AccessToken, new { paidDate = Day(0) }))
            Assert.Equal(HttpStatusCode.OK, paid.StatusCode);

        using var pay = await Send(HttpMethod.Post, $"/api/invoices/{id}/pay", intruder.AccessToken, new { paidDate = Day(0) });

        Assert.Equal(HttpStatusCode.NotFound, pay.StatusCode);
    }

    [Fact]
    public async Task Counterparty_name_taken_in_another_company_is_not_revealed()
    {
        var owner = await RegisterAsync(_client);
        var intruder = await RegisterAsync(_client);
        await CounterpartyAsync(owner.AccessToken, "Gizli Tedarikci");

        using var response = await Send(HttpMethod.Post, "/api/counterparties", intruder.AccessToken, new { name = "Gizli Tedarikci", kind = "Supplier" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    // ---------- Ids in the body are ignored (mass assignment) ----------

    [Fact]
    public async Task CompanyId_in_the_cash_position_body_changes_only_the_callers_company()
    {
        var attacker = await RegisterAsync(_client);
        var victim = await RegisterAsync(_client);

        using var put = await Send(HttpMethod.Put, "/api/companies/me/cash-position", attacker.AccessToken,
            new { companyId = victim.CompanyId, id = victim.CompanyId, openingBalance = -1m, openingBalanceDate = "2025-01-01", minimumCashBuffer = 5m });

        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        Assert.Null(await factory.WithDbAsync(db => db.Companies.Where(c => c.Id == victim.CompanyId).Select(c => c.OpeningBalance).SingleAsync()));
    }

    [Fact]
    public async Task CompanyId_in_create_bodies_is_ignored_for_planned_items_counterparties_and_invoices()
    {
        var attacker = await RegisterAsync(_client);
        var victim = await RegisterAsync(_client);
        var category = await CategoryAsync(attacker.AccessToken);

        var plan = await CreatedIdAsync(HttpMethod.Post, "/api/planned-cash-flows", attacker.AccessToken,
            new { companyId = victim.CompanyId, categoryId = category, description = "X", amount = 1m, currency = "TRY", frequency = "Once", startDate = "2026-01-01" });
        var counterparty = await CreatedIdAsync(HttpMethod.Post, "/api/counterparties", attacker.AccessToken,
            new { companyId = victim.CompanyId, name = "Cari", kind = "Customer" });
        var invoice = await CreatedIdAsync(HttpMethod.Post, "/api/invoices", attacker.AccessToken,
            new { companyId = victim.CompanyId, counterpartyId = counterparty, number = "F-1", amount = 1m, currency = "TRY", issueDate = Day(-1), dueDate = Day(1) });

        var owners = await factory.WithDbAsync(async db => new[]
        {
            await db.PlannedCashFlows.Where(p => p.Id == plan).Select(p => p.CompanyId).SingleAsync(),
            await db.Counterparties.Where(c => c.Id == counterparty).Select(c => c.CompanyId).SingleAsync(),
            await db.Invoices.Where(i => i.Id == invoice).Select(i => i.CompanyId).SingleAsync(),
        });
        Assert.All(owners, companyId => Assert.Equal(attacker.CompanyId, companyId));
    }

    // ---------- Aggregates count only the caller's rows ----------

    [Fact]
    public async Task Budget_usage_counts_only_the_callers_transactions()
    {
        var a = await RegisterAsync(_client);
        var b = await RegisterAsync(_client);
        var categoryA = await CategoryAsync(a.AccessToken, "Enerji");
        var categoryB = await CategoryAsync(b.AccessToken, "Enerji");
        using (await Send(HttpMethod.Put, "/api/budgets", a.AccessToken, new { categoryId = categoryA, month = "2025-03", amount = 1000m })) { }
        using (await Send(HttpMethod.Put, "/api/budgets", b.AccessToken, new { categoryId = categoryB, month = "2025-03", amount = 1000m })) { }
        await AddTransactionAsync(a.AccessToken, categoryA, "2025-03-10", 100m);
        await AddTransactionAsync(b.AccessToken, categoryB, "2025-03-10", 900m);

        using var usage = await Send(HttpMethod.Get, "/api/budgets/usage?month=2025-03", a.AccessToken);
        var body = await Json(usage);

        Assert.Equal(100m, body.GetProperty("totalSpent").GetDecimal());
        Assert.Equal(1000m, body.GetProperty("totalBudget").GetDecimal());
    }

    [Fact]
    public async Task Counterparty_statistics_ignore_another_companys_invoices()
    {
        var a = await RegisterAsync(_client);
        var b = await RegisterAsync(_client);
        var counterpartyA = await CounterpartyAsync(a.AccessToken, "Ortak Ad");
        var counterpartyB = await CounterpartyAsync(b.AccessToken, "Ortak Ad");
        await InvoiceAsync(a.AccessToken, counterpartyA, "F-1");
        await InvoiceAsync(b.AccessToken, counterpartyB, "F-1");
        await InvoiceAsync(b.AccessToken, counterpartyB, "F-2");

        using var list = await Send(HttpMethod.Get, "/api/counterparties", a.AccessToken);
        var items = await Json(list);

        Assert.Equal(1, items.GetArrayLength());
        Assert.Equal(1, items[0].GetProperty("openInvoiceCount").GetInt32());
    }

    [Fact]
    public async Task Upcoming_lists_only_the_callers_items_when_both_companies_have_some()
    {
        var a = await RegisterAsync(_client);
        var b = await RegisterAsync(_client);
        var planA = await PlanAsync(a.AccessToken, await CategoryAsync(a.AccessToken));
        await PlanAsync(b.AccessToken, await CategoryAsync(b.AccessToken));

        using var upcoming = await Send(HttpMethod.Get, "/api/planned-cash-flows/upcoming?from=2026-01-01&to=2026-03-31", a.AccessToken);
        var ids = (await Json(upcoming)).EnumerateArray().Select(i => i.GetProperty("plannedCashFlowId").GetGuid()).Distinct().ToArray();

        Assert.Equal([planA], ids);
    }

    // ---------- Authentication and window boundaries ----------

    [Theory]
    [InlineData("/api/companies/me/cash-position")]
    [InlineData("/api/planned-cash-flows")]
    [InlineData("/api/planned-cash-flows/upcoming")]
    [InlineData("/api/budgets")]
    public async Task Cash_planning_reads_need_a_token(string url)
    {
        using var response = await _client.SendAsync(Request(HttpMethod.Get, url));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("?from=2026-01-01&to=2027-01-02", HttpStatusCode.OK)]           // exactly 366 days
    [InlineData("?from=2026-01-01&to=2026-01-01", HttpStatusCode.OK)]           // one day
    [InlineData("?from=2026-01-01&to=2027-01-03", HttpStatusCode.BadRequest)]   // 367 days
    [InlineData("?from=2026-02-01&to=2026-01-31", HttpStatusCode.BadRequest)]   // end before start
    [InlineData("?from=2001-01-01", HttpStatusCode.OK)]                         // lone start: start + 90 days
    [InlineData("?from=1990-01-01", HttpStatusCode.BadRequest)]                 // outside 2000-2100 (S-9/S-11)
    [InlineData("?from=2026-01-01&to=2101-01-01", HttpStatusCode.BadRequest)]   // end outside 2000-2100
    [InlineData("?to=2000-01-01", HttpStatusCode.BadRequest)]                   // lone end before today
    [InlineData("?to=2099-01-01", HttpStatusCode.BadRequest)]                   // lone end too far from today
    public async Task Upcoming_window_boundaries(string query, HttpStatusCode expected)
    {
        var manager = await RegisterAsync(_client);

        using var response = await Send(HttpMethod.Get, "/api/planned-cash-flows/upcoming" + query, manager.AccessToken);

        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task Planned_item_description_over_200_characters_is_400()
    {
        var manager = await RegisterAsync(_client);
        var category = await CategoryAsync(manager.AccessToken);

        using var response = await Send(HttpMethod.Post, "/api/planned-cash-flows", manager.AccessToken,
            new { categoryId = category, description = new string('a', 201), amount = 1m, currency = "TRY", frequency = "Once", startDate = "2026-01-01" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await Json(response)).GetProperty("errors").TryGetProperty("Description", out _));
    }

    [Fact]
    public async Task Invoice_number_over_50_characters_is_400()
    {
        var manager = await RegisterAsync(_client);
        var counterparty = await CounterpartyAsync(manager.AccessToken);

        using var response = await Send(HttpMethod.Post, "/api/invoices", manager.AccessToken,
            new { counterpartyId = counterparty, number = new string('9', 51), amount = 1m, currency = "TRY", issueDate = Day(-1), dueDate = Day(1) });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await Json(response)).GetProperty("errors").TryGetProperty("Number", out _));
    }

    [Fact]
    public async Task Amount_beyond_the_column_precision_is_400_not_500()
    {
        var manager = await RegisterAsync(_client);
        var counterparty = await CounterpartyAsync(manager.AccessToken);

        // 17 integer digits: fits decimal, overflows numeric(18,2).
        using var response = await Send(HttpMethod.Post, "/api/invoices", manager.AccessToken,
            new { counterpartyId = counterparty, number = "F-1", amount = 12345678901234567m, currency = "TRY", issueDate = Day(-1), dueDate = Day(1) });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
