using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FinPulse.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using static FinPulse.IntegrationTests.Infrastructure.AuthApi;

namespace FinPulse.IntegrationTests.Security;

// Company A's manager must never read or write company B's data, whatever the request body says.
public sealed class TenantIsolationTests(ApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateApiClient();

    [Fact]
    public async Task CompanyId_in_the_body_is_ignored_and_the_user_joins_the_managers_company()
    {
        var managerA = await RegisterAsync(_client);
        var managerB = await RegisterAsync(_client);
        var email = NewEmail("mass-assignment");

        using var response = await _client.SendAsync(Request(HttpMethod.Post, "/api/users", new
        {
            fullName = "Sızma Denemesi",
            email,
            password = Password,
            role = "Manager",
            companyId = managerB.CompanyId,
        }, managerA.AccessToken));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var id = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var storedCompany = await factory.WithDbAsync(db => db.Users.Where(u => u.Id == id).Select(u => u.CompanyId).SingleAsync());
        Assert.Equal(managerA.CompanyId, storedCompany);
        Assert.NotEqual(managerB.CompanyId, storedCompany);
    }

    [Fact]
    public async Task Users_created_by_A_never_appear_in_company_B()
    {
        var managerA = await RegisterAsync(_client);
        var managerB = await RegisterAsync(_client);

        await CreateMemberAsync(_client, managerA, "Viewer");
        await CreateMemberAsync(_client, managerA, "Manager");

        var companyBUsers = await factory.WithDbAsync(db => db.Users.Where(u => u.CompanyId == managerB.CompanyId).Select(u => u.Id).ToListAsync());
        Assert.Equal([managerB.UserId], companyBUsers);
    }

    [Fact]
    public async Task Each_token_sees_only_its_own_company_profile()
    {
        var managerA = await RegisterAsync(_client);
        var managerB = await RegisterAsync(_client);

        var meA = await GetMeOkAsync(_client, managerA.AccessToken);
        var meB = await GetMeOkAsync(_client, managerB.AccessToken);

        Assert.Equal(managerA.CompanyId, meA.CompanyId);
        Assert.Equal(managerB.CompanyId, meB.CompanyId);
        Assert.NotEqual(meA.CompanyName, meB.CompanyName);
    }

    [Fact]
    public async Task Token_with_another_companys_id_but_wrong_signature_is_rejected()
    {
        var managerA = await RegisterAsync(_client);
        var managerB = await RegisterAsync(_client);
        var claims = TokenForge.ClaimsFor(managerA, "Manager");
        claims["company_id"] = managerB.CompanyId.ToString();

        using var response = await PostCreateUserAsync(_client, TokenForge.WithPayload(managerA.AccessToken, claims), NewEmail());

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
