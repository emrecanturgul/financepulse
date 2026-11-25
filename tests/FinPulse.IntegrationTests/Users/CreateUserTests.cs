using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FinPulse.IntegrationTests.Infrastructure;
using static FinPulse.IntegrationTests.Infrastructure.AuthApi;

namespace FinPulse.IntegrationTests.Users;

public sealed class CreateUserTests(ApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateApiClient();

    [Fact]
    public async Task Manager_creates_a_viewer_in_its_own_company()
    {
        var manager = await RegisterAsync(_client);
        var email = NewEmail("viewer");

        using var response = await PostCreateUserAsync(_client, manager.AccessToken, email);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var id = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        Assert.Equal($"/api/users/{id}", response.Headers.Location?.OriginalString);

        var viewer = await LoginAsync(_client, email);
        var me = await GetMeOkAsync(_client, viewer.AccessToken);
        Assert.Equal(id, me.Id);
        Assert.Equal("Viewer", me.Role);
        Assert.Equal(manager.CompanyId, me.CompanyId);
    }

    [Fact]
    public async Task Viewer_cannot_create_users()
    {
        var manager = await RegisterAsync(_client);
        var viewer = await CreateMemberAsync(_client, manager, "Viewer");

        using var response = await PostCreateUserAsync(_client, viewer.AccessToken, NewEmail());

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Viewer_is_refused_before_the_body_is_read()
    {
        // 403 rather than 400: authorization runs first, so a viewer cannot probe validation rules.
        var manager = await RegisterAsync(_client);
        var viewer = await CreateMemberAsync(_client, manager, "Viewer");

        using var response = await _client.SendAsync(RawJson("/api/users", "{ broken", viewer.AccessToken));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Create_user_without_token_returns_401()
    {
        using var response = await PostCreateUserAsync(_client, accessToken: null, NewEmail());

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Manager_can_create_another_manager()
    {
        var manager = await RegisterAsync(_client);

        var second = await CreateMemberAsync(_client, manager, "Manager");

        var me = await GetMeOkAsync(_client, second.AccessToken);
        Assert.Equal("Manager", me.Role);
        Assert.Equal(manager.CompanyId, me.CompanyId);
    }

    [Fact]
    public async Task Existing_email_returns_409()
    {
        var manager = await RegisterAsync(_client);
        var other = await RegisterAsync(_client);

        using var response = await PostCreateUserAsync(_client, manager.AccessToken, other.Email.ToUpperInvariant());

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Theory]
    [InlineData("9")]
    [InlineData("0")]
    public async Task Undefined_numeric_role_returns_400_validation_problem(string role)
    {
        var manager = await RegisterAsync(_client);

        using var response = await _client.SendAsync(RawJson("/api/users",
            $"{{\"fullName\":\"Veli\",\"email\":\"{NewEmail()}\",\"password\":\"{Password}\",\"role\":{role}}}", manager.AccessToken));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.True(problem.RootElement.GetProperty("errors").TryGetProperty("Role", out _));
    }

    [Fact]
    public async Task Unknown_role_name_returns_400()
    {
        var manager = await RegisterAsync(_client);

        using var response = await PostCreateUserAsync(_client, manager.AccessToken, NewEmail(), role: "Admin");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }
}
