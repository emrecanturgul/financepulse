using System.Net;
using System.Text.Json;
using FinPulse.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using static FinPulse.IntegrationTests.Infrastructure.AuthApi;

namespace FinPulse.IntegrationTests.Auth;

public sealed class RegisterAndLoginTests(ApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateApiClient();

    [Fact]
    public async Task Register_creates_company_and_manager_and_starts_a_session()
    {
        var email = NewEmail();

        using var response = await PostRegisterAsync(_client, email);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("/api/auth/me", response.Headers.Location?.OriginalString);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.False(string.IsNullOrEmpty(body.RootElement.GetProperty("accessToken").GetString()));
        Assert.True(body.RootElement.TryGetProperty("expiresAt", out _));
        // The refresh token travels only in the HttpOnly cookie, never in a body JavaScript can read.
        Assert.False(body.RootElement.TryGetProperty("refreshToken", out _));

        var me = await GetMeOkAsync(_client, body.RootElement.GetProperty("accessToken").GetString()!);
        Assert.Equal(email, me.Email);
        Assert.Equal("Manager", me.Role);
    }

    [Fact]
    public async Task Refresh_cookie_is_httponly_secure_strict_and_scoped_to_auth_endpoints()
    {
        using var response = await PostRegisterAsync(_client, NewEmail());

        var cookie = RefreshSetCookie(response)!.ToLowerInvariant();
        Assert.Contains("httponly", cookie);
        Assert.Contains("secure", cookie);
        Assert.Contains("samesite=strict", cookie);
        Assert.Contains("path=/api/auth", cookie);
        Assert.Contains("expires=", cookie);
        Assert.Matches("^[A-Za-z0-9_-]{43}$", ReadRefreshToken(response));
    }

    [Fact]
    public async Task Database_stores_only_the_refresh_token_hash()
    {
        using var response = await PostRegisterAsync(_client, NewEmail());
        var token = ReadRefreshToken(response);

        var storedValues = await factory.WithDbAsync(db => db.RefreshTokens.Select(t => t.TokenHash).ToListAsync());

        Assert.DoesNotContain(token, storedValues);
    }

    [Fact]
    public async Task Register_with_existing_email_in_other_case_returns_409_problem()
    {
        var email = NewEmail();
        await RegisterAsync(_client, email);

        using var response = await PostRegisterAsync(_client, "  " + email.ToUpperInvariant() + " ");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(409, problem.RootElement.GetProperty("status").GetInt32());
        Assert.False(string.IsNullOrEmpty(problem.RootElement.GetProperty("title").GetString()));
        Assert.False(string.IsNullOrEmpty(problem.RootElement.GetProperty("detail").GetString()));
        Assert.True(problem.RootElement.TryGetProperty("traceId", out _));
        Assert.Null(RefreshSetCookie(response));
    }

    [Fact]
    public async Task Register_with_invalid_fields_returns_400_with_errors_per_field()
    {
        using var response = await _client.SendAsync(Request(HttpMethod.Post, "/api/auth/register",
            new { companyName = "", fullName = "", email = "not-an-email", password = "short" }));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(400, problem.RootElement.GetProperty("status").GetInt32());
        var fields = problem.RootElement.GetProperty("errors").EnumerateObject().Select(p => p.Name).Order().ToArray();
        Assert.Equal(["CompanyName", "Email", "FullName", "Password"], fields);
        Assert.True(problem.RootElement.TryGetProperty("traceId", out _));
    }

    [Fact]
    public async Task Login_returns_a_new_session()
    {
        var registered = await RegisterAsync(_client);

        using var response = await PostLoginAsync(_client, registered.Email.ToUpperInvariant());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotEqual(registered.RefreshToken, ReadRefreshToken(response));
        var me = await GetMeOkAsync(_client, await ReadAccessTokenAsync(response));
        Assert.Equal(registered.UserId, me.Id);
    }

    [Fact]
    public async Task Wrong_password_and_unknown_email_get_the_same_401_problem()
    {
        var registered = await RegisterAsync(_client);

        using var wrongPassword = await PostLoginAsync(_client, registered.Email, "yanlis-parola-123");
        using var unknownEmail = await PostLoginAsync(_client, NewEmail("nobody"), "yanlis-parola-123");

        Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknownEmail.StatusCode);
        Assert.Equal("application/problem+json", wrongPassword.Content.Headers.ContentType?.MediaType);
        Assert.Equal(await ProblemWithoutTraceIdAsync(wrongPassword), await ProblemWithoutTraceIdAsync(unknownEmail));
        Assert.Null(RefreshSetCookie(wrongPassword));
    }

    [Fact]
    public async Task Login_with_password_over_128_characters_is_rejected_before_hashing()
    {
        using var response = await PostLoginAsync(_client, NewEmail(), new string('p', 129));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("/api/auth/register", "{\"email\": ")]
    [InlineData("/api/auth/login", "not json at all")]
    [InlineData("/api/auth/login", "")]
    [InlineData("/api/auth/login", "{\"email\": 42, \"password\": []}")]
    public async Task Unreadable_body_returns_400_problem_without_internal_details(string url, string json)
    {
        using var response = await _client.SendAsync(RawJson(url, json));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("System.", body);
        Assert.DoesNotContain("LoginCommand", body);
        Assert.DoesNotContain("RegisterCommand", body);
    }

    [Fact]
    public async Task Me_returns_the_profile_of_the_token_owner()
    {
        var session = await RegisterAsync(_client);

        var me = await GetMeOkAsync(_client, session.AccessToken);

        Assert.Equal(session.UserId, me.Id);
        Assert.Equal(session.Email, me.Email);
        Assert.Equal("Ayşe Yılmaz", me.FullName);
        Assert.Equal(session.CompanyId, me.CompanyId);
        Assert.False(string.IsNullOrEmpty(me.CompanyName));
    }

    [Fact]
    public async Task Me_without_token_returns_401()
    {
        using var response = await GetMeAsync(_client, accessToken: null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Me_for_a_deleted_user_returns_401_problem()
    {
        var session = await RegisterAsync(_client);
        await factory.WithDbAsync(db => db.Users.Where(u => u.Id == session.UserId).ExecuteDeleteAsync());

        using var response = await GetMeAsync(_client, session.AccessToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    private static async Task<string> ProblemWithoutTraceIdAsync(HttpResponseMessage response)
    {
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return string.Join("|", json.RootElement.EnumerateObject()
            .Where(p => p.Name != "traceId")
            .Select(p => $"{p.Name}={p.Value}"));
    }
}
