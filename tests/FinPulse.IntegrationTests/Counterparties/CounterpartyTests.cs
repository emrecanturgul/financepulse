using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FinPulse.IntegrationTests.Infrastructure;
using static FinPulse.IntegrationTests.Infrastructure.AuthApi;

namespace FinPulse.IntegrationTests.Counterparties;

public sealed class CounterpartyTests(ApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateApiClient();

    private Task<HttpResponseMessage> Send(HttpMethod method, string url, string token, object? body = null) =>
        _client.SendAsync(Request(method, url, body, token));

    private static async Task<JsonElement> Json(HttpResponseMessage response) => await response.Content.ReadFromJsonAsync<JsonElement>();

    private async Task<Guid> CreateAsync(string token, string name, string kind = "Customer", string? taxNumber = null)
    {
        using var response = await Send(HttpMethod.Post, "/api/counterparties", token, new { name, kind, taxNumber });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await Json(response)).GetProperty("id").GetGuid();
    }

    private async Task<Guid> InvoiceAsync(string token, Guid counterpartyId, string number, string issue, string due)
    {
        using var response = await Send(HttpMethod.Post, "/api/invoices", token,
            new { counterpartyId, number, amount = 100m, currency = "TRY", issueDate = issue, dueDate = due });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await Json(response)).GetProperty("id").GetGuid();
    }

    private async Task PayAsync(string token, Guid invoiceId, string paidDate)
    {
        using var response = await Send(HttpMethod.Post, $"/api/invoices/{invoiceId}/pay", token, new { paidDate });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static string Day(DateOnly date) => date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    [Fact]
    public async Task Create_returns_201_and_list_filters_by_kind()
    {
        var manager = await RegisterAsync(_client);
        await CreateAsync(manager.AccessToken, "Zeta Ltd.", "Supplier", "1234567890");
        await CreateAsync(manager.AccessToken, "Alfa A.Ş.", "Customer", "12345678901");

        using var all = await Send(HttpMethod.Get, "/api/counterparties", manager.AccessToken);
        using var suppliers = await Send(HttpMethod.Get, "/api/counterparties?kind=Supplier", manager.AccessToken);

        var items = await Json(all);
        Assert.Equal(2, items.GetArrayLength());
        // Ordered by name.
        Assert.Equal("Alfa A.Ş.", items[0].GetProperty("name").GetString());
        Assert.Equal("Customer", items[0].GetProperty("kind").GetString());
        Assert.Equal(0, items[0].GetProperty("openInvoiceCount").GetInt32());
        Assert.Equal(JsonValueKind.Null, items[0].GetProperty("averageDelayDays").ValueKind);
        var only = await Json(suppliers);
        Assert.Equal(1, only.GetArrayLength());
        Assert.Equal("Zeta Ltd.", only[0].GetProperty("name").GetString());
        Assert.Equal("1234567890", only[0].GetProperty("taxNumber").GetString());
    }

    [Fact]
    public async Task Blank_tax_number_is_stored_as_null()
    {
        var manager = await RegisterAsync(_client);

        using var response = await Send(HttpMethod.Post, "/api/counterparties", manager.AccessToken,
            new { name = "Vergisiz", kind = "Customer", taxNumber = "  " });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(JsonValueKind.Null, (await Json(response)).GetProperty("taxNumber").ValueKind);
    }

    [Theory]
    [InlineData("", "Customer", null, "Name")]
    [InlineData("Ad", "Customer", "123456789", "TaxNumber")]
    [InlineData("Ad", "Customer", "123456789012", "TaxNumber")]
    [InlineData("Ad", "Customer", "12345abcde", "TaxNumber")]
    // Arabic-indic digits must not pass as digits.
    [InlineData("Ad", "Customer", "١٢٣٤٥٦٧٨٩٠", "TaxNumber")]
    public async Task Invalid_counterparty_returns_400_with_field_error(string name, string kind, string? taxNumber, string field)
    {
        var manager = await RegisterAsync(_client);

        using var response = await Send(HttpMethod.Post, "/api/counterparties", manager.AccessToken, new { name, kind, taxNumber });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await Json(response)).GetProperty("errors").TryGetProperty(field, out _));
    }

    [Fact]
    public async Task Unknown_kind_name_is_rejected_with_400()
    {
        var manager = await RegisterAsync(_client);

        using var response = await Send(HttpMethod.Post, "/api/counterparties", manager.AccessToken, new { name = "Ad", kind = "Nobody" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Too_long_name_returns_400()
    {
        var manager = await RegisterAsync(_client);

        using var response = await Send(HttpMethod.Post, "/api/counterparties", manager.AccessToken,
            new { name = new string('a', 201), kind = "Customer" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Duplicate_name_in_the_same_company_is_409_but_another_company_may_reuse_it()
    {
        var first = await RegisterAsync(_client);
        var second = await RegisterAsync(_client);
        await CreateAsync(first.AccessToken, "Ayni Ad");

        using var duplicate = await Send(HttpMethod.Post, "/api/counterparties", first.AccessToken, new { name = " Ayni Ad ", kind = "Supplier" });
        using var otherCompany = await Send(HttpMethod.Post, "/api/counterparties", second.AccessToken, new { name = "Ayni Ad", kind = "Customer" });

        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal(HttpStatusCode.Created, otherCompany.StatusCode);
    }

    [Fact]
    public async Task List_counts_open_invoices_and_averages_the_delay_of_paid_ones()
    {
        var manager = await RegisterAsync(_client);
        var customer = await CreateAsync(manager.AccessToken, "Gecikmeli");
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var issue = Day(today.AddDays(-60));
        // Delays +3, -2, +2 -> (3 - 2 + 2) / 3 = 1.0; two more invoices stay unpaid.
        var due = today.AddDays(-30);
        var late3 = await InvoiceAsync(manager.AccessToken, customer, "A-1", issue, Day(due));
        var early2 = await InvoiceAsync(manager.AccessToken, customer, "A-2", issue, Day(due));
        var late2 = await InvoiceAsync(manager.AccessToken, customer, "A-3", issue, Day(due));
        await InvoiceAsync(manager.AccessToken, customer, "A-4", issue, Day(due));
        await InvoiceAsync(manager.AccessToken, customer, "A-5", issue, Day(today.AddDays(10)));
        await PayAsync(manager.AccessToken, late3, Day(due.AddDays(3)));
        await PayAsync(manager.AccessToken, early2, Day(due.AddDays(-2)));
        await PayAsync(manager.AccessToken, late2, Day(due.AddDays(2)));

        using var response = await Send(HttpMethod.Get, "/api/counterparties", manager.AccessToken);
        var item = (await Json(response))[0];

        Assert.Equal(2, item.GetProperty("openInvoiceCount").GetInt32());
        Assert.Equal(1.0m, item.GetProperty("averageDelayDays").GetDecimal());
    }

    [Fact]
    public async Task Average_delay_is_rounded_to_one_decimal()
    {
        var manager = await RegisterAsync(_client);
        var customer = await CreateAsync(manager.AccessToken, "Yuvarlama");
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var issue = Day(today.AddDays(-60));
        var due = today.AddDays(-30);
        // Delays 1, 0, 0 -> 0.333... -> 0.3.
        var a = await InvoiceAsync(manager.AccessToken, customer, "B-1", issue, Day(due));
        var b = await InvoiceAsync(manager.AccessToken, customer, "B-2", issue, Day(due));
        var c = await InvoiceAsync(manager.AccessToken, customer, "B-3", issue, Day(due));
        await PayAsync(manager.AccessToken, a, Day(due.AddDays(1)));
        await PayAsync(manager.AccessToken, b, Day(due));
        await PayAsync(manager.AccessToken, c, Day(due));

        using var response = await Send(HttpMethod.Get, "/api/counterparties", manager.AccessToken);

        Assert.Equal(0.3m, (await Json(response))[0].GetProperty("averageDelayDays").GetDecimal());
    }

    [Fact]
    public async Task Delete_is_204_then_404_and_blocked_with_409_while_invoices_exist()
    {
        var manager = await RegisterAsync(_client);
        var withInvoice = await CreateAsync(manager.AccessToken, "Faturali");
        var free = await CreateAsync(manager.AccessToken, "Faturasiz");
        var invoice = await InvoiceAsync(manager.AccessToken, withInvoice, "C-1", "2026-01-01", "2026-02-01");

        using var blocked = await Send(HttpMethod.Delete, $"/api/counterparties/{withInvoice}", manager.AccessToken);
        using var deleted = await Send(HttpMethod.Delete, $"/api/counterparties/{free}", manager.AccessToken);
        using var again = await Send(HttpMethod.Delete, $"/api/counterparties/{free}", manager.AccessToken);
        using var deleteInvoice = await Send(HttpMethod.Delete, $"/api/invoices/{invoice}", manager.AccessToken);
        using var nowFree = await Send(HttpMethod.Delete, $"/api/counterparties/{withInvoice}", manager.AccessToken);

        Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, again.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, deleteInvoice.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, nowFree.StatusCode);
    }

    [Fact]
    public async Task Another_company_never_sees_or_deletes_the_counterparty()
    {
        var owner = await RegisterAsync(_client);
        var intruder = await RegisterAsync(_client);
        var id = await CreateAsync(owner.AccessToken, "Ozel Cari");

        using var list = await Send(HttpMethod.Get, "/api/counterparties", intruder.AccessToken);
        using var delete = await Send(HttpMethod.Delete, $"/api/counterparties/{id}", intruder.AccessToken);

        Assert.Equal(0, (await Json(list)).GetArrayLength());
        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);
    }

    [Fact]
    public async Task Viewer_reads_but_cannot_create_or_delete()
    {
        var manager = await RegisterAsync(_client);
        var id = await CreateAsync(manager.AccessToken, "Cari");
        var viewer = await CreateMemberAsync(_client, manager, "Viewer");

        using var list = await Send(HttpMethod.Get, "/api/counterparties", viewer.AccessToken);
        using var create = await Send(HttpMethod.Post, "/api/counterparties", viewer.AccessToken, new { name = "Yeni", kind = "Customer" });
        using var delete = await Send(HttpMethod.Delete, $"/api/counterparties/{id}", viewer.AccessToken);

        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, delete.StatusCode);
    }

    [Fact]
    public async Task Unauthenticated_requests_are_rejected()
    {
        using var response = await _client.SendAsync(Request(HttpMethod.Get, "/api/counterparties"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
