using FinPulse.Domain.Entities;
using FinPulse.Domain.Enums;

namespace FinPulse.UnitTests.Domain;

public sealed class UserTests
{
    private static readonly DateTimeOffset UtcNow = new(2026, 11, 25, 10, 0, 0, TimeSpan.Zero);

    private static User CreateUser(
        Guid? companyId = null,
        string email = "ali@finpulse.local",
        string passwordHash = "hash",
        string fullName = "Ali Veli",
        UserRole role = UserRole.Viewer,
        DateTimeOffset? createdAt = null) =>
        new(companyId ?? Guid.NewGuid(), email, passwordHash, fullName, role, createdAt ?? UtcNow);

    [Fact]
    public void Email_is_trimmed_and_lowercased()
    {
        var user = CreateUser(email: "  Ali.Veli@FinPulse.LOCAL ");

        Assert.Equal("ali.veli@finpulse.local", user.Email);
    }

    [Fact]
    public void NormalizeEmail_ignores_the_current_culture()
    {
        // Under tr-TR, "I".ToLower() is a dotless "ı"; login lookups would then miss the stored row.
        var original = System.Globalization.CultureInfo.CurrentCulture;
        try
        {
            System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("tr-TR");
            Assert.Equal("info@finpulse.local", User.NormalizeEmail("INFO@FINPULSE.LOCAL"));
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = original;
        }
    }

    [Fact]
    public void Name_is_trimmed()
    {
        Assert.Equal("Ali Veli", CreateUser(fullName: "  Ali Veli  ").FullName);
    }

    [Fact]
    public void New_user_gets_a_time_ordered_id()
    {
        Assert.Equal(7, CreateUser().Id.Version);
    }

    [Fact]
    public void Empty_company_is_rejected()
    {
        Assert.Throws<ArgumentException>(() => CreateUser(companyId: Guid.Empty));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("no-at-sign")]
    public void Email_without_at_sign_is_rejected(string email)
    {
        Assert.Throws<ArgumentException>(() => CreateUser(email: email));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void Empty_password_hash_is_rejected(string hash)
    {
        Assert.Throws<ArgumentException>(() => CreateUser(passwordHash: hash));
    }

    [Fact]
    public void Empty_full_name_is_rejected()
    {
        Assert.Throws<ArgumentException>(() => CreateUser(fullName: " "));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public void Undefined_role_is_rejected(int role)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => CreateUser(role: (UserRole)role));
    }

    [Fact]
    public void Local_time_is_rejected()
    {
        Assert.Throws<ArgumentException>(() => CreateUser(createdAt: new DateTimeOffset(2026, 11, 25, 13, 0, 0, TimeSpan.FromHours(3))));
    }

    [Fact]
    public void ChangePasswordHash_replaces_the_hash()
    {
        var user = CreateUser(passwordHash: "old");

        user.ChangePasswordHash("new");

        Assert.Equal("new", user.PasswordHash);
    }

    [Fact]
    public void ChangePasswordHash_rejects_empty_value()
    {
        var user = CreateUser();

        Assert.Throws<ArgumentException>(() => user.ChangePasswordHash(" "));
        Assert.Equal("hash", user.PasswordHash);
    }
}
