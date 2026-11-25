using System.Net;
using FinPulse.IntegrationTests.Infrastructure;
using Microsoft.IdentityModel.Tokens;
using static FinPulse.IntegrationTests.Infrastructure.AuthApi;

namespace FinPulse.IntegrationTests.Security;

// Every token the API did not issue itself, or that is no longer valid, must end in 401.
public sealed class JwtValidationTests(ApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateApiClient();

    [Fact]
    public async Task Token_signed_with_the_api_key_is_accepted()
    {
        // Control case: proves the forge builds tokens the API understands, so the rejections below are meaningful.
        var session = await RegisterAsync(_client);
        var token = TokenForge.Create(factory.SigningKey, TokenForge.ClaimsFor(session, "Manager"));

        using var response = await GetMeAsync(_client, token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Token_signed_with_another_key_is_rejected()
    {
        var session = await RegisterAsync(_client);

        using var response = await GetMeAsync(_client, TokenForge.Create(TokenForge.RandomKey(), TokenForge.ClaimsFor(session, "Manager")));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Unsigned_alg_none_token_is_rejected()
    {
        var session = await RegisterAsync(_client);

        using var response = await GetMeAsync(_client, TokenForge.Unsigned(TokenForge.ClaimsFor(session, "Manager")));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Token_with_a_stronger_but_unexpected_algorithm_is_rejected()
    {
        var session = await RegisterAsync(_client);
        var token = TokenForge.Create(factory.SigningKey, TokenForge.ClaimsFor(session, "Manager"),
            algorithm: SecurityAlgorithms.HmacSha512);

        using var response = await GetMeAsync(_client, token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Viewer_promoting_itself_in_the_payload_is_rejected()
    {
        var manager = await RegisterAsync(_client);
        var viewer = await CreateMemberAsync(_client, manager, "Viewer");
        var promoted = TokenForge.WithPayload(viewer.AccessToken, TokenForge.ClaimsFor(viewer, "Manager"));

        using var response = await PostCreateUserAsync(_client, promoted, NewEmail());

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("other-issuer", ApiFactory.Audience)]
    [InlineData(ApiFactory.Issuer, "other-audience")]
    public async Task Token_for_another_issuer_or_audience_is_rejected(string issuer, string audience)
    {
        var session = await RegisterAsync(_client);
        var token = TokenForge.Create(factory.SigningKey, TokenForge.ClaimsFor(session, "Manager"), issuer, audience);

        using var response = await GetMeAsync(_client, token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Token_expired_beyond_the_30_second_skew_is_rejected()
    {
        var session = await RegisterAsync(_client);
        var now = DateTime.UtcNow;
        var token = TokenForge.Create(factory.SigningKey, TokenForge.ClaimsFor(session, "Manager"),
            notBefore: now.AddMinutes(-20), expires: now.AddMinutes(-1));

        using var response = await GetMeAsync(_client, token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Token_not_valid_yet_is_rejected()
    {
        var session = await RegisterAsync(_client);
        var now = DateTime.UtcNow;
        var token = TokenForge.Create(factory.SigningKey, TokenForge.ClaimsFor(session, "Manager"),
            notBefore: now.AddMinutes(5), expires: now.AddMinutes(20));

        using var response = await GetMeAsync(_client, token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("garbage")]
    [InlineData("a.b.c")]
    [InlineData("")]
    public async Task Malformed_bearer_value_is_rejected(string token)
    {
        using var response = await GetMeAsync(_client, token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
