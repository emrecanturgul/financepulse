using System.Buffers.Binary;
using FinPulse.Application.Abstractions.Authentication;
using FinPulse.Domain.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using PasswordVerificationResult = FinPulse.Application.Abstractions.Authentication.PasswordVerificationResult;

namespace FinPulse.UnitTests.Infrastructure;

public sealed class PasswordHasherTests : IDisposable
{
    private readonly ServiceProvider _provider = TestServices.Build();
    private readonly IPasswordHasher _hasher;

    public PasswordHasherTests() => _hasher = _provider.GetRequiredService<IPasswordHasher>();

    public void Dispose() => _provider.Dispose();

    [Fact]
    public void Hash_uses_identity_v3_format_with_pbkdf2_sha512_220000_iterations_and_16_byte_salt()
    {
        var bytes = Convert.FromBase64String(_hasher.Hash("uzun-bir-parola"));

        Assert.Equal(0x01, bytes[0]);
        Assert.Equal(2u, BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(1)));      // KeyDerivationPrf.HMACSHA512
        Assert.Equal(220_000u, BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(5)));
        Assert.Equal(16u, BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(9)));
        Assert.Equal(1 + 4 + 4 + 4 + 16 + 32, bytes.Length);
    }

    [Fact]
    public void Same_password_gets_a_different_salt_each_time()
    {
        Assert.NotEqual(_hasher.Hash("uzun-bir-parola"), _hasher.Hash("uzun-bir-parola"));
    }

    [Fact]
    public void Correct_password_verifies()
    {
        var hash = _hasher.Hash("uzun-bir-parola");

        Assert.Equal(PasswordVerificationResult.Success, _hasher.Verify(hash, "uzun-bir-parola"));
    }

    [Theory]
    [InlineData("Uzun-bir-parola")]
    [InlineData("uzun-bir-parola ")]
    [InlineData("")]
    public void Different_password_fails(string attempt)
    {
        var hash = _hasher.Hash("uzun-bir-parola");

        Assert.Equal(PasswordVerificationResult.Failed, _hasher.Verify(hash, attempt));
    }

    [Fact]
    public void Turkish_dotted_and_dotless_i_are_different_passwords()
    {
        var hash = _hasher.Hash("şifreIı");

        Assert.Equal(PasswordVerificationResult.Success, _hasher.Verify(hash, "şifreIı"));
        Assert.Equal(PasswordVerificationResult.Failed, _hasher.Verify(hash, "şifreİi"));
    }

    [Fact]
    public void Hash_with_fewer_iterations_asks_for_rehash()
    {
        // A hash made with Identity's default (100,000) stands in for accounts created before the upgrade.
        var legacy = new PasswordHasher<User>(Options.Create(new PasswordHasherOptions { IterationCount = 100_000 }))
            .HashPassword(null!, "uzun-bir-parola");

        Assert.Equal(PasswordVerificationResult.SuccessRehashNeeded, _hasher.Verify(legacy, "uzun-bir-parola"));
        Assert.Equal(PasswordVerificationResult.Failed, _hasher.Verify(legacy, "yanlis-parola"));
    }

    [Fact]
    public void Empty_password_cannot_be_hashed()
    {
        Assert.Throws<ArgumentException>(() => _hasher.Hash(""));
    }

    [Fact]
    public void Corrupt_stored_hash_is_a_server_error_not_a_failed_login()
    {
        Assert.Throws<FormatException>(() => _hasher.Verify("not base64 !!", "uzun-bir-parola"));
    }
}
