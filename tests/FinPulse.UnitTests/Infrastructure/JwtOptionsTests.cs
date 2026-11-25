using System.Security.Cryptography;
using FinPulse.Infrastructure.Authentication;

namespace FinPulse.UnitTests.Infrastructure;

public sealed class JwtOptionsTests
{
    private static JwtOptions Options(
        string issuer = "FinPulse.Api",
        string audience = "FinPulse.Client",
        string? signingKey = null,
        int accessTokenMinutes = 15,
        int refreshTokenDays = 7) => new()
    {
        Issuer = issuer,
        Audience = audience,
        SigningKey = signingKey ?? Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
        AccessTokenMinutes = accessTokenMinutes,
        RefreshTokenDays = refreshTokenDays,
    };

    [Fact]
    public void Valid_options_pass()
    {
        Options().Validate();
    }

    [Fact]
    public void Defaults_are_15_minutes_and_7_days()
    {
        var options = new JwtOptions();

        Assert.Equal(15, options.AccessTokenMinutes);
        Assert.Equal(7, options.RefreshTokenDays);
    }

    [Fact]
    public void Missing_key_fails()
    {
        // This is what a machine without user-secrets would hit at startup.
        var exception = Assert.Throws<InvalidOperationException>(() => Options(signingKey: "").Validate());

        Assert.Contains("SigningKey", exception.Message);
    }

    [Fact]
    public void Key_shorter_than_32_bytes_fails()
    {
        var shortKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(31));

        Assert.Throws<InvalidOperationException>(() => Options(signingKey: shortKey).Validate());
    }

    [Fact]
    public void Non_base64_key_fails()
    {
        Assert.Throws<InvalidOperationException>(() => Options(signingKey: "this is not base64 but it is long enough!!").Validate());
    }

    [Theory]
    [InlineData("", "FinPulse.Client")]
    [InlineData("FinPulse.Api", " ")]
    public void Missing_issuer_or_audience_fails(string issuer, string audience)
    {
        Assert.Throws<InvalidOperationException>(() => Options(issuer: issuer, audience: audience).Validate());
    }

    [Theory]
    [InlineData(0, 7)]
    [InlineData(15, 0)]
    [InlineData(-1, 7)]
    public void Non_positive_lifetimes_fail(int minutes, int days)
    {
        Assert.Throws<InvalidOperationException>(() =>
            Options(accessTokenMinutes: minutes, refreshTokenDays: days).Validate());
    }

    [Fact]
    public void Error_message_never_contains_the_key()
    {
        var shortKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(16));

        var exception = Assert.Throws<InvalidOperationException>(() => Options(signingKey: shortKey).Validate());

        Assert.DoesNotContain(shortKey, exception.Message);
    }
}
