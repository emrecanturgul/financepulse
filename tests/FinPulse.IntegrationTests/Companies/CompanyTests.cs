using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FinPulse.IntegrationTests.Infrastructure;
using static FinPulse.IntegrationTests.Infrastructure.AuthApi;

namespace FinPulse.IntegrationTests.Companies;

public sealed class CompanyTests(ApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateApiClient();

    private Task<HttpResponseMessage> GetCompanyAsync(string? accessToken) =>
        _client.SendAsync(Request(HttpMethod.Get, "/api/companies/me", accessToken: accessToken));

    private Task<HttpResponseMessage> PutCompanyAsync(string? accessToken, object body) =>
        _client.SendAsync(Request(HttpMethod.Put, "/api/companies/me", body, accessToken));

    private static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>();

    [Fact]
    public async Task Manager_and_viewer_read_their_own_company()
    {
        var manager = await RegisterAsync(_client);
        var viewer = await CreateMemberAsync(_client, manager, "Viewer");

        foreach (var session in new[] { manager, viewer })
        {
            using var response = await GetCompanyAsync(session.AccessToken);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var company = await ReadJsonAsync(response);
            Assert.Equal(manager.CompanyId, company.GetProperty("id").GetGuid());
            Assert.Equal("TRY", company.GetProperty("baseCurrency").GetString());
        }
    }

    [Fact]
    public async Task Manager_updates_name_and_tax_number()
    {
        var manager = await RegisterAsync(_client);

        using var update = await PutCompanyAsync(manager.AccessToken, new { name = "  Yeni Ad Tekstil A.Ş.  ", taxNumber = "1234567890" });

        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        using var read = await GetCompanyAsync(manager.AccessToken);
        var company = await ReadJsonAsync(read);
        Assert.Equal("Yeni Ad Tekstil A.Ş.", company.GetProperty("name").GetString());
        Assert.Equal("1234567890", company.GetProperty("taxNumber").GetString());
    }

    [Fact]
    public async Task Empty_tax_number_clears_it()
    {
        var manager = await RegisterAsync(_client);
        (await PutCompanyAsync(manager.AccessToken, new { name = "A", taxNumber = "12345678901" })).Dispose();

        using var update = await PutCompanyAsync(manager.AccessToken, new { name = "A", taxNumber = "" });

        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        Assert.Equal(JsonValueKind.Null, (await ReadJsonAsync(update)).GetProperty("taxNumber").ValueKind);
    }

    [Theory]
    [InlineData("123")]
    [InlineData("12345678901234")]
    [InlineData("12345abcde")]
    public async Task Invalid_tax_number_returns_400_with_field_error(string taxNumber)
    {
        var manager = await RegisterAsync(_client);

        using var response = await PutCompanyAsync(manager.AccessToken, new { name = "A", taxNumber });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await ReadJsonAsync(response)).GetProperty("errors").TryGetProperty("TaxNumber", out _));
    }

    [Fact]
    public async Task Viewer_cannot_update_the_company()
    {
        var manager = await RegisterAsync(_client);
        var viewer = await CreateMemberAsync(_client, manager, "Viewer");

        using var response = await PutCompanyAsync(viewer.AccessToken, new { name = "Ele geçirildi" });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Without_token_both_endpoints_return_401()
    {
        using var read = await GetCompanyAsync(accessToken: null);
        using var update = await PutCompanyAsync(accessToken: null, new { name = "X" });

        Assert.Equal(HttpStatusCode.Unauthorized, read.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, update.StatusCode);
    }

    [Fact]
    public async Task An_id_in_the_body_cannot_redirect_the_update_to_another_company()
    {
        var attacker = await RegisterAsync(_client);
        var victim = await RegisterAsync(_client);
        using var before = await GetCompanyAsync(victim.AccessToken);
        var victimName = (await ReadJsonAsync(before)).GetProperty("name").GetString();

        using var update = await PutCompanyAsync(attacker.AccessToken,
            new { id = victim.CompanyId, companyId = victim.CompanyId, name = "Saldırgan değiştirdi" });

        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        Assert.Equal(attacker.CompanyId, (await ReadJsonAsync(update)).GetProperty("id").GetGuid());
        using var after = await GetCompanyAsync(victim.AccessToken);
        Assert.Equal(victimName, (await ReadJsonAsync(after)).GetProperty("name").GetString());
    }

    [Fact]
    public async Task Base_currency_and_creation_time_in_the_body_are_ignored()
    {
        var manager = await RegisterAsync(_client);
        using var before = await GetCompanyAsync(manager.AccessToken);
        var createdAt = (await ReadJsonAsync(before)).GetProperty("createdAt").GetDateTimeOffset();

        using var update = await PutCompanyAsync(manager.AccessToken,
            new { name = "Kur Değiştirme Denemesi", baseCurrency = "USD", createdAt = "2000-01-01T00:00:00Z" });

        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        var company = await ReadJsonAsync(update);
        Assert.Equal("TRY", company.GetProperty("baseCurrency").GetString());
        Assert.Equal(createdAt, company.GetProperty("createdAt").GetDateTimeOffset());
    }
}
