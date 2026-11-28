using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FinPulse.IntegrationTests.Infrastructure;
using static FinPulse.IntegrationTests.Infrastructure.AuthApi;

namespace FinPulse.IntegrationTests.Invoices;

public sealed class InvoiceTests(ApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateApiClient();

    private static string Day(int offsetFromToday) =>
        DateOnly.FromDateTime(DateTime.UtcNow).AddDays(offsetFromToday).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private Task<HttpResponseMessage> Send(HttpMethod method, string url, string token, object? body = null) =>
        _client.SendAsync(Request(method, url, body, token));

    private static async Task<JsonElement> Json(HttpResponseMessage response) => await response.Content.ReadFromJsonAsync<JsonElement>();

    private async Task<Guid> CounterpartyAsync(string token, string name = "Musteri", string kind = "Customer")
    {
        using var response = await Send(HttpMethod.Post, "/api/counterparties", token, new { name, kind });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await Json(response)).GetProperty("id").GetGuid();
    }

    private Task<HttpResponseMessage> PostInvoice(string token, Guid counterpartyId, string number, string issue, string due, decimal amount = 100m, string currency = "TRY") =>
        Send(HttpMethod.Post, "/api/invoices", token, new { counterpartyId, number, amount, currency, issueDate = issue, dueDate = due });

    private async Task<Guid> InvoiceAsync(string token, Guid counterpartyId, string number, string issue, string due)
    {
        using var response = await PostInvoice(token, counterpartyId, number, issue, due);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await Json(response)).GetProperty("id").GetGuid();
    }

    [Fact]
    public async Task Create_returns_201_with_the_contract_shape()
    {
        var manager = await RegisterAsync(_client);
        var supplier = await CounterpartyAsync(manager.AccessToken, "Tedarikci", "Supplier");

        using var response = await PostInvoice(manager.AccessToken, supplier, " F-100 ", Day(-5), Day(25), 1234.56m, "USD");
        var body = await Json(response);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(supplier, body.GetProperty("counterpartyId").GetGuid());
        Assert.Equal("Tedarikci", body.GetProperty("counterpartyName").GetString());
        Assert.Equal("Supplier", body.GetProperty("kind").GetString());
        Assert.Equal("F-100", body.GetProperty("number").GetString());
        Assert.Equal(1234.56m, body.GetProperty("amount").GetDecimal());
        Assert.Equal("USD", body.GetProperty("currency").GetString());
        Assert.Equal(Day(-5), body.GetProperty("issueDate").GetString());
        Assert.Equal(Day(25), body.GetProperty("dueDate").GetString());
        Assert.Equal(JsonValueKind.Null, body.GetProperty("paidDate").ValueKind);
        Assert.Equal(JsonValueKind.Null, body.GetProperty("delayDays").ValueKind);
        Assert.False(body.GetProperty("isOverdue").GetBoolean());
    }

    [Theory]
    [InlineData("", 100, "TRY", false, "Number")]
    [InlineData("F-1", 0, "TRY", false, "Amount")]
    [InlineData("F-1", -5, "TRY", false, "Amount")]
    [InlineData("F-1", 10.555, "TRY", false, "Amount")]
    // Due date one day before the issue date.
    [InlineData("F-1", 100, "TRY", true, "DueDate")]
    public async Task Invalid_invoice_returns_400_with_field_error(string number, decimal amount, string currency, bool dueBeforeIssue, string field)
    {
        var manager = await RegisterAsync(_client);
        var counterparty = await CounterpartyAsync(manager.AccessToken);
        var due = dueBeforeIssue ? Day(-1) : Day(10);

        using var response = await PostInvoice(manager.AccessToken, counterparty, number, Day(0), due, amount, currency);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await Json(response)).GetProperty("errors").TryGetProperty(field, out _));
    }

    [Fact]
    public async Task Unknown_currency_name_is_rejected_with_400()
    {
        var manager = await RegisterAsync(_client);
        var counterparty = await CounterpartyAsync(manager.AccessToken);

        using var response = await PostInvoice(manager.AccessToken, counterparty, "F-1", Day(0), Day(10), 100m, "XXX");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Due_date_equal_to_issue_date_is_allowed()
    {
        var manager = await RegisterAsync(_client);
        var counterparty = await CounterpartyAsync(manager.AccessToken);

        using var response = await PostInvoice(manager.AccessToken, counterparty, "F-1", Day(0), Day(0));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task Duplicate_number_is_409_for_the_same_counterparty_only()
    {
        var manager = await RegisterAsync(_client);
        var first = await CounterpartyAsync(manager.AccessToken, "Bir");
        var second = await CounterpartyAsync(manager.AccessToken, "Iki");
        await InvoiceAsync(manager.AccessToken, first, "F-1", Day(-1), Day(10));

        using var duplicate = await PostInvoice(manager.AccessToken, first, "F-1", Day(-1), Day(10));
        using var otherCounterparty = await PostInvoice(manager.AccessToken, second, "F-1", Day(-1), Day(10));

        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal(HttpStatusCode.Created, otherCounterparty.StatusCode);
    }

    [Fact]
    public async Task Unknown_or_foreign_counterparty_is_404_on_create()
    {
        var owner = await RegisterAsync(_client);
        var intruder = await RegisterAsync(_client);
        var counterparty = await CounterpartyAsync(owner.AccessToken);

        using var foreign = await PostInvoice(intruder.AccessToken, counterparty, "F-1", Day(-1), Day(10));
        using var unknown = await PostInvoice(intruder.AccessToken, Guid.NewGuid(), "F-1", Day(-1), Day(10));

        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
    }

    [Fact]
    public async Task List_is_ordered_by_due_date_and_filters_by_status_and_counterparty()
    {
        var manager = await RegisterAsync(_client);
        var a = await CounterpartyAsync(manager.AccessToken, "A");
        var b = await CounterpartyAsync(manager.AccessToken, "B");
        var overdue = await InvoiceAsync(manager.AccessToken, a, "OVERDUE", Day(-40), Day(-10));
        await InvoiceAsync(manager.AccessToken, a, "FUTURE", Day(-1), Day(20));
        var paid = await InvoiceAsync(manager.AccessToken, b, "PAID", Day(-40), Day(-20));
        // Due today is not overdue yet.
        await InvoiceAsync(manager.AccessToken, b, "TODAY", Day(-5), Day(0));
        using (var pay = await Send(HttpMethod.Post, $"/api/invoices/{paid}/pay", manager.AccessToken, new { paidDate = Day(-18) }))
            Assert.Equal(HttpStatusCode.OK, pay.StatusCode);

        async Task<string[]> Numbers(string query)
        {
            using var response = await Send(HttpMethod.Get, "/api/invoices" + query, manager.AccessToken);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return (await Json(response)).GetProperty("items").EnumerateArray().Select(i => i.GetProperty("number").GetString()!).ToArray();
        }

        Assert.Equal(["PAID", "OVERDUE", "TODAY", "FUTURE"], await Numbers(""));
        Assert.Equal(["OVERDUE", "TODAY", "FUTURE"], await Numbers("?status=open"));
        Assert.Equal(["PAID"], await Numbers("?status=paid"));
        Assert.Equal(["OVERDUE"], await Numbers("?status=overdue"));
        // Case-insensitive status.
        Assert.Equal(["OVERDUE"], await Numbers("?status=OVERDUE"));
        Assert.Equal(["OVERDUE", "FUTURE"], await Numbers($"?counterpartyId={a}"));
        Assert.Equal(["OVERDUE"], await Numbers($"?counterpartyId={a}&status=overdue"));

        using var detail = await Send(HttpMethod.Get, "/api/invoices?status=overdue", manager.AccessToken);
        var item = (await Json(detail)).GetProperty("items")[0];
        Assert.Equal(overdue, item.GetProperty("id").GetGuid());
        Assert.True(item.GetProperty("isOverdue").GetBoolean());
        Assert.Equal("A", item.GetProperty("counterpartyName").GetString());
    }

    [Fact]
    public async Task List_is_paged_with_total_count()
    {
        var manager = await RegisterAsync(_client);
        var counterparty = await CounterpartyAsync(manager.AccessToken);
        for (var i = 1; i <= 5; i++)
            await InvoiceAsync(manager.AccessToken, counterparty, $"N-{i}", Day(-30), Day(i));

        using var second = await Send(HttpMethod.Get, "/api/invoices?page=2&pageSize=2", manager.AccessToken);
        using var beyond = await Send(HttpMethod.Get, "/api/invoices?page=9&pageSize=2", manager.AccessToken);

        var body = await Json(second);
        Assert.Equal(5, body.GetProperty("totalCount").GetInt32());
        Assert.Equal(2, body.GetProperty("page").GetInt32());
        Assert.Equal(2, body.GetProperty("pageSize").GetInt32());
        Assert.Equal(["N-3", "N-4"], body.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("number").GetString()).ToArray());
        Assert.Equal(0, (await Json(beyond)).GetProperty("items").GetArrayLength());
    }

    [Theory]
    [InlineData("?page=0", "Page")]
    [InlineData("?pageSize=0", "PageSize")]
    [InlineData("?pageSize=201", "PageSize")]
    [InlineData("?status=late", "Status")]
    public async Task Invalid_list_query_returns_400(string query, string field)
    {
        var manager = await RegisterAsync(_client);

        using var response = await Send(HttpMethod.Get, "/api/invoices" + query, manager.AccessToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await Json(response)).GetProperty("errors").TryGetProperty(field, out _));
    }

    [Fact]
    public async Task Pay_sets_the_paid_date_and_delay_and_a_second_pay_is_409()
    {
        var manager = await RegisterAsync(_client);
        var counterparty = await CounterpartyAsync(manager.AccessToken);
        var id = await InvoiceAsync(manager.AccessToken, counterparty, "F-1", Day(-30), Day(-10));

        using var pay = await Send(HttpMethod.Post, $"/api/invoices/{id}/pay", manager.AccessToken, new { paidDate = Day(-4) });
        using var again = await Send(HttpMethod.Post, $"/api/invoices/{id}/pay", manager.AccessToken, new { paidDate = Day(-3) });
        var body = await Json(pay);

        Assert.Equal(HttpStatusCode.OK, pay.StatusCode);
        Assert.Equal(Day(-4), body.GetProperty("paidDate").GetString());
        Assert.Equal(6, body.GetProperty("delayDays").GetInt32());
        // Paid invoices are never overdue, whatever their due date.
        Assert.False(body.GetProperty("isOverdue").GetBoolean());
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
    }

    [Fact]
    public async Task Paying_early_gives_a_negative_delay()
    {
        var manager = await RegisterAsync(_client);
        var counterparty = await CounterpartyAsync(manager.AccessToken);
        var id = await InvoiceAsync(manager.AccessToken, counterparty, "F-1", Day(-30), Day(-10));

        using var pay = await Send(HttpMethod.Post, $"/api/invoices/{id}/pay", manager.AccessToken, new { paidDate = Day(-12) });

        Assert.Equal(-2, (await Json(pay)).GetProperty("delayDays").GetInt32());
    }

    [Fact]
    public async Task Pay_rejects_a_future_date_and_a_date_before_issue()
    {
        var manager = await RegisterAsync(_client);
        var counterparty = await CounterpartyAsync(manager.AccessToken);
        var id = await InvoiceAsync(manager.AccessToken, counterparty, "F-1", Day(-10), Day(10));

        using var future = await Send(HttpMethod.Post, $"/api/invoices/{id}/pay", manager.AccessToken, new { paidDate = Day(2) });
        using var beforeIssue = await Send(HttpMethod.Post, $"/api/invoices/{id}/pay", manager.AccessToken, new { paidDate = Day(-11) });
        using var today = await Send(HttpMethod.Post, $"/api/invoices/{id}/pay", manager.AccessToken, new { paidDate = Day(0) });

        Assert.Equal(HttpStatusCode.BadRequest, future.StatusCode);
        Assert.True((await Json(future)).GetProperty("errors").TryGetProperty("PaidDate", out _));
        Assert.Equal(HttpStatusCode.BadRequest, beforeIssue.StatusCode);
        Assert.True((await Json(beforeIssue)).GetProperty("errors").TryGetProperty("PaidDate", out _));
        Assert.Equal(HttpStatusCode.OK, today.StatusCode);
    }

    [Fact]
    public async Task Delete_is_204_then_404()
    {
        var manager = await RegisterAsync(_client);
        var counterparty = await CounterpartyAsync(manager.AccessToken);
        var id = await InvoiceAsync(manager.AccessToken, counterparty, "F-1", Day(-10), Day(10));

        using var delete = await Send(HttpMethod.Delete, $"/api/invoices/{id}", manager.AccessToken);
        using var again = await Send(HttpMethod.Delete, $"/api/invoices/{id}", manager.AccessToken);
        using var list = await Send(HttpMethod.Get, "/api/invoices", manager.AccessToken);

        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, again.StatusCode);
        Assert.Equal(0, (await Json(list)).GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task Another_company_never_sees_pays_or_deletes_the_invoice()
    {
        var owner = await RegisterAsync(_client);
        var intruder = await RegisterAsync(_client);
        var counterparty = await CounterpartyAsync(owner.AccessToken);
        var id = await InvoiceAsync(owner.AccessToken, counterparty, "F-1", Day(-10), Day(10));

        using var list = await Send(HttpMethod.Get, "/api/invoices", intruder.AccessToken);
        using var byCounterparty = await Send(HttpMethod.Get, $"/api/invoices?counterpartyId={counterparty}", intruder.AccessToken);
        using var pay = await Send(HttpMethod.Post, $"/api/invoices/{id}/pay", intruder.AccessToken, new { paidDate = Day(0) });
        using var delete = await Send(HttpMethod.Delete, $"/api/invoices/{id}", intruder.AccessToken);

        Assert.Equal(0, (await Json(list)).GetProperty("totalCount").GetInt32());
        Assert.Equal(0, (await Json(byCounterparty)).GetProperty("totalCount").GetInt32());
        Assert.Equal(HttpStatusCode.NotFound, pay.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);
    }

    [Fact]
    public async Task Viewer_reads_but_cannot_create_pay_or_delete()
    {
        var manager = await RegisterAsync(_client);
        var counterparty = await CounterpartyAsync(manager.AccessToken);
        var id = await InvoiceAsync(manager.AccessToken, counterparty, "F-1", Day(-10), Day(10));
        var viewer = await CreateMemberAsync(_client, manager, "Viewer");

        using var list = await Send(HttpMethod.Get, "/api/invoices", viewer.AccessToken);
        using var create = await PostInvoice(viewer.AccessToken, counterparty, "F-2", Day(-1), Day(5));
        using var pay = await Send(HttpMethod.Post, $"/api/invoices/{id}/pay", viewer.AccessToken, new { paidDate = Day(0) });
        using var delete = await Send(HttpMethod.Delete, $"/api/invoices/{id}", viewer.AccessToken);

        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, pay.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, delete.StatusCode);
    }

    [Fact]
    public async Task Unauthenticated_requests_are_rejected()
    {
        using var response = await _client.SendAsync(Request(HttpMethod.Get, "/api/invoices"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
