using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace FinPulse.IntegrationTests.Infrastructure;

public sealed record Session(string AccessToken, string RefreshToken, string Email, Guid UserId, Guid CompanyId);

public sealed record MeResponse(Guid Id, string Email, string FullName, string Role, Guid CompanyId, string CompanyName);

// Thin HTTP helpers so each test reads as the scenario it checks.
public static class AuthApi
{
    public const string RefreshCookieName = "finpulse_refresh";
    public const string Password = "uzun-bir-parola-2026";

    // Unique per call because all tests share one database.
    public static string NewEmail(string prefix = "user") => $"{prefix}-{Guid.NewGuid():N}@finpulse.local";

    public static HttpRequestMessage Request(HttpMethod method, string url, object? body = null, string? accessToken = null, string? refreshToken = null)
    {
        var request = new HttpRequestMessage(method, url);
        if (body is not null)
            request.Content = JsonContent.Create(body);
        if (accessToken is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        if (refreshToken is not null)
            request.Headers.Add("Cookie", $"{RefreshCookieName}={refreshToken}");
        return request;
    }

    public static HttpRequestMessage RawJson(string url, string json, string? accessToken = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        };
        if (accessToken is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return request;
    }

    public static Task<HttpResponseMessage> PostRegisterAsync(HttpClient client, string email, string password = Password, string? companyName = null) =>
        client.SendAsync(Request(HttpMethod.Post, "/api/auth/register", new
        {
            companyName = companyName ?? $"Test Şirketi {Guid.NewGuid():N}",
            fullName = "Ayşe Yılmaz",
            email,
            password,
        }));

    public static Task<HttpResponseMessage> PostLoginAsync(HttpClient client, string email, string password = Password) =>
        client.SendAsync(Request(HttpMethod.Post, "/api/auth/login", new { email, password }));

    public static Task<HttpResponseMessage> PostRefreshAsync(HttpClient client, string? refreshToken) =>
        client.SendAsync(Request(HttpMethod.Post, "/api/auth/refresh", refreshToken: refreshToken));

    public static Task<HttpResponseMessage> PostLogoutAsync(HttpClient client, string? refreshToken) =>
        client.SendAsync(Request(HttpMethod.Post, "/api/auth/logout", refreshToken: refreshToken));

    public static Task<HttpResponseMessage> GetMeAsync(HttpClient client, string? accessToken) =>
        client.SendAsync(Request(HttpMethod.Get, "/api/auth/me", accessToken: accessToken));

    public static Task<HttpResponseMessage> PostCreateUserAsync(HttpClient client, string? accessToken, string email, string role = "Viewer") =>
        client.SendAsync(Request(HttpMethod.Post, "/api/users", new { fullName = "Veli Kaya", email, password = Password, role }, accessToken));

    public static async Task<Session> RegisterAsync(HttpClient client, string? email = null)
    {
        email ??= NewEmail("manager");
        using var response = await PostRegisterAsync(client, email);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await ToSessionAsync(client, response, email);
    }

    public static async Task<Session> LoginAsync(HttpClient client, string email, string password = Password)
    {
        using var response = await PostLoginAsync(client, email, password);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ToSessionAsync(client, response, email);
    }

    // A manager of a fresh company creates a user with the given role, who then logs in.
    public static async Task<Session> CreateMemberAsync(HttpClient client, Session manager, string role)
    {
        var email = NewEmail(role.ToLowerInvariant());
        using var response = await PostCreateUserAsync(client, manager.AccessToken, email, role);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await LoginAsync(client, email);
    }

    public static async Task<MeResponse> GetMeOkAsync(HttpClient client, string accessToken)
    {
        using var response = await GetMeAsync(client, accessToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<MeResponse>())!;
    }

    public static async Task<string> ReadAccessTokenAsync(HttpResponseMessage response)
    {
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.GetProperty("accessToken").GetString()!;
    }

    // Returns the raw Set-Cookie header for the refresh cookie, or null when the response did not set one.
    public static string? RefreshSetCookie(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Set-Cookie", out var values)
            ? values.FirstOrDefault(v => v.StartsWith(RefreshCookieName + "=", StringComparison.Ordinal))
            : null;

    public static string ReadRefreshToken(HttpResponseMessage response)
    {
        var header = RefreshSetCookie(response) ?? throw new InvalidOperationException("No refresh cookie in the response.");
        var pair = header.Split(';')[0];
        return pair[(RefreshCookieName.Length + 1)..];
    }

    private static async Task<Session> ToSessionAsync(HttpClient client, HttpResponseMessage response, string email)
    {
        var accessToken = await ReadAccessTokenAsync(response);
        var me = await GetMeOkAsync(client, accessToken);
        return new Session(accessToken, ReadRefreshToken(response), email, me.Id, me.CompanyId);
    }
}
