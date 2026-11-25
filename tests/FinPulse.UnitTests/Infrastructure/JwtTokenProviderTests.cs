using FinPulse.Application.Abstractions.Authentication;
using FinPulse.Domain.Entities;
using FinPulse.Domain.Enums;
using FinPulse.Infrastructure.Authentication;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace FinPulse.UnitTests.Infrastructure;

public sealed class JwtTokenProviderTests : IDisposable
{
    private static readonly DateTimeOffset Start = new(2026, 11, 25, 10, 0, 0, TimeSpan.Zero);

    private readonly ManualTimeProvider _clock = new(Start);
    private readonly JwtOptions _options = TestServices.CreateJwtOptions(accessTokenMinutes: 15, refreshTokenDays: 7);
    private readonly ServiceProvider _provider;
    private readonly ITokenProvider _tokens;
    private readonly User _user = new(Guid.NewGuid(), "Ayse@FinPulse.local", "hash", "Ayşe", UserRole.Viewer, Start);

    public JwtTokenProviderTests()
    {
        _provider = TestServices.Build(_clock, _options);
        _tokens = _provider.GetRequiredService<ITokenProvider>();
    }

    public void Dispose() => _provider.Dispose();

    private TokenValidationParameters ValidationParameters(DateTimeOffset now) => new()
    {
        ValidIssuer = _options.Issuer,
        ValidAudience = _options.Audience,
        IssuerSigningKey = new SymmetricSecurityKey(_options.GetSigningKeyBytes()),
        ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
        ClockSkew = TimeSpan.Zero,
        // Pins validation to the fake clock instead of the machine time.
        LifetimeValidator = (notBefore, expires, _, _) => notBefore <= now.UtcDateTime && now.UtcDateTime < expires,
    };

    [Fact]
    public void Access_token_carries_only_identifiers_and_role()
    {
        var token = new JsonWebToken(_tokens.CreateAccessToken(_user).Token);

        Assert.Equal(_user.Id.ToString(), token.GetClaim(FinPulseClaimTypes.UserId).Value);
        Assert.Equal("ayse@finpulse.local", token.GetClaim(FinPulseClaimTypes.Email).Value);
        Assert.Equal(_user.CompanyId.ToString(), token.GetClaim(FinPulseClaimTypes.CompanyId).Value);
        Assert.Equal("Viewer", token.GetClaim(FinPulseClaimTypes.Role).Value);
        Assert.True(Guid.TryParse(token.Id, out _));
        Assert.Equal("HS256", token.Alg);

        var allowed = new[] { "sub", "email", "company_id", "role", "jti", "iss", "aud", "iat", "nbf", "exp" };
        Assert.All(token.Claims, claim => Assert.Contains(claim.Type, allowed));
    }

    [Fact]
    public void Access_token_lives_exactly_the_configured_minutes()
    {
        var accessToken = _tokens.CreateAccessToken(_user);
        var token = new JsonWebToken(accessToken.Token);

        Assert.Equal(Start.AddMinutes(15), accessToken.ExpiresAt);
        Assert.Equal(Start.UtcDateTime, token.IssuedAt);
        Assert.Equal(Start.UtcDateTime, token.ValidFrom);
        Assert.Equal(Start.AddMinutes(15).UtcDateTime, token.ValidTo);
    }

    [Fact]
    public void Each_access_token_gets_a_unique_id()
    {
        var first = new JsonWebToken(_tokens.CreateAccessToken(_user).Token);
        var second = new JsonWebToken(_tokens.CreateAccessToken(_user).Token);

        Assert.NotEqual(first.Id, second.Id);
    }

    [Fact]
    public async Task Access_token_validates_with_the_api_settings_until_it_expires()
    {
        var token = _tokens.CreateAccessToken(_user).Token;
        var handler = new JsonWebTokenHandler();

        var valid = await handler.ValidateTokenAsync(token, ValidationParameters(Start.AddMinutes(14)));
        var expired = await handler.ValidateTokenAsync(token, ValidationParameters(Start.AddMinutes(15)));

        Assert.True(valid.IsValid);
        Assert.False(expired.IsValid);
    }

    [Fact]
    public async Task Access_token_signed_with_another_key_is_rejected()
    {
        var token = _tokens.CreateAccessToken(_user).Token;
        var parameters = ValidationParameters(Start);
        parameters.IssuerSigningKey = new SymmetricSecurityKey(TestServices.CreateJwtOptions().GetSigningKeyBytes());

        var result = await new JsonWebTokenHandler().ValidateTokenAsync(token, parameters);

        Assert.False(result.IsValid);
    }

    [Fact]
    public void Refresh_token_is_256_bit_base64url_and_only_its_hash_is_for_storage()
    {
        var refresh = _tokens.CreateRefreshToken();

        Assert.Equal(43, refresh.Token.Length);
        Assert.Matches("^[A-Za-z0-9_-]{43}$", refresh.Token);
        Assert.Matches("^[0-9A-F]{64}$", refresh.TokenHash);
        Assert.Equal(_tokens.HashRefreshToken(refresh.Token), refresh.TokenHash);
        Assert.DoesNotContain(refresh.Token, refresh.TokenHash);
    }

    [Fact]
    public void Refresh_token_expires_after_the_configured_days()
    {
        Assert.Equal(Start.AddDays(7), _tokens.CreateRefreshToken().ExpiresAt);
    }

    [Fact]
    public void Refresh_tokens_are_unique()
    {
        var tokens = Enumerable.Range(0, 100).Select(_ => _tokens.CreateRefreshToken().Token).ToHashSet();

        Assert.Equal(100, tokens.Count);
    }

    [Fact]
    public void Refresh_token_hash_is_deterministic()
    {
        Assert.Equal(_tokens.HashRefreshToken("abc"), _tokens.HashRefreshToken("abc"));
        Assert.NotEqual(_tokens.HashRefreshToken("abc"), _tokens.HashRefreshToken("abd"));
    }
}
