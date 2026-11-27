using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FinPulse.IntegrationTests.Infrastructure;
using static FinPulse.IntegrationTests.Infrastructure.AuthApi;

namespace FinPulse.IntegrationTests.Categories;

public sealed class CategoryTests(ApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateApiClient();

    private Task<HttpResponseMessage> Send(HttpMethod method, string url, string token, object? body = null) =>
        _client.SendAsync(Request(method, url, body, token));

    private static async Task<JsonElement> Json(HttpResponseMessage response) => await response.Content.ReadFromJsonAsync<JsonElement>();

    private async Task<Guid> CreateAsync(string token, string name, string type = "Expense")
    {
        using var response = await Send(HttpMethod.Post, "/api/categories", token, new { name, type });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await Json(response)).GetProperty("id").GetGuid();
    }

    [Fact]
    public async Task Manager_creates_lists_renames_and_deletes_a_category()
    {
        var manager = await RegisterAsync(_client);
        var salesId = await CreateAsync(manager.AccessToken, "Satış Gelirleri", "Income");
        var rentId = await CreateAsync(manager.AccessToken, "Kira");

        using var list = await Send(HttpMethod.Get, "/api/categories", manager.AccessToken);
        var items = (await Json(list)).EnumerateArray().ToArray();
        Assert.Equal(new[] { salesId, rentId }, items.Select(i => i.GetProperty("id").GetGuid()));
        Assert.Equal("Income", items[0].GetProperty("type").GetString());

        using var rename = await Send(HttpMethod.Put, $"/api/categories/{rentId}", manager.AccessToken, new { name = "  Ofis Kirası " });
        Assert.Equal(HttpStatusCode.OK, rename.StatusCode);
        Assert.Equal("Ofis Kirası", (await Json(rename)).GetProperty("name").GetString());

        using var delete = await Send(HttpMethod.Delete, $"/api/categories/{rentId}", manager.AccessToken);
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
    }

    [Fact]
    public async Task Duplicate_name_in_the_same_company_returns_409_but_another_company_may_use_it()
    {
        var a = await RegisterAsync(_client);
        var b = await RegisterAsync(_client);
        await CreateAsync(a.AccessToken, "Hammadde");

        using var duplicate = await Send(HttpMethod.Post, "/api/categories", a.AccessToken, new { name = "Hammadde", type = "Expense" });
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);

        await CreateAsync(b.AccessToken, "Hammadde");
    }

    [Fact]
    public async Task Renaming_onto_an_existing_name_returns_409()
    {
        var manager = await RegisterAsync(_client);
        await CreateAsync(manager.AccessToken, "Enerji");
        var otherId = await CreateAsync(manager.AccessToken, "Su");

        using var response = await Send(HttpMethod.Put, $"/api/categories/{otherId}", manager.AccessToken, new { name = "Enerji" });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Viewer_lists_but_cannot_change_categories()
    {
        var manager = await RegisterAsync(_client);
        var id = await CreateAsync(manager.AccessToken, "Vergi");
        var viewer = await CreateMemberAsync(_client, manager, "Viewer");

        using var list = await Send(HttpMethod.Get, "/api/categories", viewer.AccessToken);
        using var create = await Send(HttpMethod.Post, "/api/categories", viewer.AccessToken, new { name = "X", type = "Expense" });
        using var rename = await Send(HttpMethod.Put, $"/api/categories/{id}", viewer.AccessToken, new { name = "Y" });
        using var delete = await Send(HttpMethod.Delete, $"/api/categories/{id}", viewer.AccessToken);

        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, rename.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, delete.StatusCode);
    }

    [Fact]
    public async Task Another_company_category_looks_like_a_missing_one()
    {
        var owner = await RegisterAsync(_client);
        var intruder = await RegisterAsync(_client);
        var id = await CreateAsync(owner.AccessToken, "Gizli Kategori");

        using var rename = await Send(HttpMethod.Put, $"/api/categories/{id}", intruder.AccessToken, new { name = "Ele geçti" });
        using var delete = await Send(HttpMethod.Delete, $"/api/categories/{id}", intruder.AccessToken);
        using var intruderList = await Send(HttpMethod.Get, "/api/categories", intruder.AccessToken);

        Assert.Equal(HttpStatusCode.NotFound, rename.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);
        Assert.Empty((await Json(intruderList)).EnumerateArray());
    }

    [Fact]
    public async Task Category_with_transactions_cannot_be_deleted()
    {
        var manager = await RegisterAsync(_client);
        var id = await CreateAsync(manager.AccessToken, "Personel");
        (await Send(HttpMethod.Post, "/api/transactions", manager.AccessToken,
            new { categoryId = id, date = "2025-06-02", amount = 1000m, currency = "TRY" })).Dispose();

        using var response = await Send(HttpMethod.Delete, $"/api/categories/{id}", manager.AccessToken);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Theory]
    [InlineData("{\"name\":\"\",\"type\":\"Expense\"}", "Name")]
    [InlineData("{\"name\":\"X\",\"type\":9}", "Type")]
    public async Task Invalid_category_returns_400_with_field_error(string json, string field)
    {
        var manager = await RegisterAsync(_client);
        var request = RawJson("/api/categories", json, manager.AccessToken);

        using var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await Json(response)).GetProperty("errors").TryGetProperty(field, out _));
    }
}
