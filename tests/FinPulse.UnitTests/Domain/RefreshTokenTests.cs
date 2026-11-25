using FinPulse.Domain.Entities;

namespace FinPulse.UnitTests.Domain;

public sealed class RefreshTokenTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 25, 10, 0, 0, TimeSpan.Zero);

    private static RefreshToken CreateToken(DateTimeOffset? expiresAt = null) =>
        new(Guid.NewGuid(), "ABCDEF", expiresAt ?? Now.AddDays(7));

    [Fact]
    public void New_token_is_active_before_expiry()
    {
        Assert.True(CreateToken().IsActive(Now));
    }

    [Fact]
    public void Token_is_inactive_at_the_exact_expiry_time()
    {
        var token = CreateToken(expiresAt: Now);

        Assert.False(token.IsActive(Now));
    }

    [Fact]
    public void Revoked_token_is_inactive()
    {
        var token = CreateToken();

        token.Revoke(Now);

        Assert.False(token.IsActive(Now));
        Assert.Equal(Now, token.RevokedAt);
    }

    [Fact]
    public void Second_revoke_keeps_the_first_revocation_time()
    {
        var token = CreateToken();

        token.Revoke(Now);
        token.Revoke(Now.AddHours(1));

        Assert.Equal(Now, token.RevokedAt);
    }

    [Fact]
    public void Empty_user_is_rejected()
    {
        Assert.Throws<ArgumentException>(() => new RefreshToken(Guid.Empty, "ABCDEF", Now.AddDays(1)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void Empty_hash_is_rejected(string hash)
    {
        Assert.Throws<ArgumentException>(() => new RefreshToken(Guid.NewGuid(), hash, Now.AddDays(1)));
    }

    [Fact]
    public void Local_expiry_time_is_rejected()
    {
        Assert.Throws<ArgumentException>(() =>
            new RefreshToken(Guid.NewGuid(), "ABCDEF", new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.FromHours(3))));
    }
}
