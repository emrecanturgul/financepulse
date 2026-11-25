using System.Net;
using FinPulse.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using static FinPulse.IntegrationTests.Infrastructure.AuthApi;

namespace FinPulse.IntegrationTests.Auth;

public sealed class RefreshAndLogoutTests(ApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateApiClient();

    [Fact]
    public async Task Refresh_rotates_the_refresh_token_and_returns_a_working_access_token()
    {
        var session = await RegisterAsync(_client);

        using var response = await PostRefreshAsync(_client, session.RefreshToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var rotated = ReadRefreshToken(response);
        Assert.NotEqual(session.RefreshToken, rotated);
        var me = await GetMeOkAsync(_client, await ReadAccessTokenAsync(response));
        Assert.Equal(session.UserId, me.Id);
    }

    [Fact]
    public async Task Refresh_without_cookie_returns_401_problem()
    {
        using var response = await PostRefreshAsync(_client, refreshToken: null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Refresh_with_unknown_token_returns_401()
    {
        using var response = await PostRefreshAsync(_client, "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Reused_refresh_token_returns_401_and_ends_every_session_of_that_user()
    {
        var first = await RegisterAsync(_client);
        var second = await LoginAsync(_client, first.Email);
        var bystander = await RegisterAsync(_client);

        using var rotation = await PostRefreshAsync(_client, first.RefreshToken);
        var rotated = ReadRefreshToken(rotation);

        // The old token coming back means it was copied; the server cannot tell thief from owner.
        using var replay = await PostRefreshAsync(_client, first.RefreshToken);
        Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);

        using var afterReplayRotated = await PostRefreshAsync(_client, rotated);
        using var afterReplaySecond = await PostRefreshAsync(_client, second.RefreshToken);
        using var otherUser = await PostRefreshAsync(_client, bystander.RefreshToken);

        Assert.Equal(HttpStatusCode.Unauthorized, afterReplayRotated.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, afterReplaySecond.StatusCode);
        Assert.Equal(HttpStatusCode.OK, otherUser.StatusCode);

        var active = await factory.WithDbAsync(db =>
            db.RefreshTokens.CountAsync(t => t.UserId == first.UserId && t.RevokedAt == null));
        Assert.Equal(0, active);
    }

    [Fact]
    public async Task Parallel_refreshes_with_one_token_let_exactly_one_win()
    {
        var session = await RegisterAsync(_client);

        var responses = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => PostRefreshAsync(_client, session.RefreshToken)));

        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.OK));
        Assert.All(responses.Where(r => r.StatusCode != HttpStatusCode.OK),
            r => Assert.Equal(HttpStatusCode.Unauthorized, r.StatusCode));
        foreach (var response in responses)
            response.Dispose();
    }

    [Fact]
    public async Task Expired_refresh_token_returns_401()
    {
        var session = await RegisterAsync(_client);

        factory.Clock.Offset = TimeSpan.FromDays(7) + TimeSpan.FromMinutes(1);
        try
        {
            using var response = await PostRefreshAsync(_client, session.RefreshToken);

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }
        finally
        {
            factory.Clock.Offset = TimeSpan.Zero;
        }
    }

    [Fact]
    public async Task Refresh_token_still_works_just_before_expiry()
    {
        var session = await RegisterAsync(_client);

        factory.Clock.Offset = TimeSpan.FromDays(7) - TimeSpan.FromMinutes(1);
        try
        {
            using var response = await PostRefreshAsync(_client, session.RefreshToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
        finally
        {
            factory.Clock.Offset = TimeSpan.Zero;
        }
    }

    [Fact]
    public async Task Logout_revokes_the_session_and_deletes_the_cookie()
    {
        var session = await RegisterAsync(_client);

        using var logout = await PostLogoutAsync(_client, session.RefreshToken);

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        var cookie = RefreshSetCookie(logout)!.ToLowerInvariant();
        Assert.Contains("expires=thu, 01 jan 1970", cookie);
        Assert.Contains("path=/api/auth", cookie);

        using var refresh = await PostRefreshAsync(_client, session.RefreshToken);
        Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
    }

    [Fact]
    public async Task Logout_ends_only_its_own_session()
    {
        var first = await RegisterAsync(_client);
        var second = await LoginAsync(_client, first.Email);

        using var logout = await PostLogoutAsync(_client, first.RefreshToken);
        using var refresh = await PostRefreshAsync(_client, second.RefreshToken);

        Assert.Equal(HttpStatusCode.OK, refresh.StatusCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("unknown-token")]
    public async Task Logout_answers_204_even_without_a_valid_session(string? refreshToken)
    {
        using var response = await PostLogoutAsync(_client, refreshToken);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task Second_logout_keeps_the_first_revocation_time()
    {
        var session = await RegisterAsync(_client);
        using (await PostLogoutAsync(_client, session.RefreshToken)) { }
        var firstRevokedAt = await RevokedAtAsync(session.UserId);

        using var again = await PostLogoutAsync(_client, session.RefreshToken);

        Assert.Equal(HttpStatusCode.NoContent, again.StatusCode);
        Assert.Equal(firstRevokedAt, await RevokedAtAsync(session.UserId));
    }

    private Task<DateTimeOffset?> RevokedAtAsync(Guid userId) =>
        factory.WithDbAsync(db => db.RefreshTokens.Where(t => t.UserId == userId).Select(t => t.RevokedAt).SingleAsync());
}
