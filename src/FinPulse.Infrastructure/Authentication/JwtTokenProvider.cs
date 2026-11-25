using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using FinPulse.Application.Abstractions.Authentication;
using FinPulse.Domain.Entities;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace FinPulse.Infrastructure.Authentication;

// JsonWebTokenHandler is the newer handler that ASP.NET Core's JwtBearer also uses to validate.
internal sealed class JwtTokenProvider(JwtOptions options, TimeProvider timeProvider) : ITokenProvider
{
    private readonly JsonWebTokenHandler _handler = new();

    // HS256: one shared secret signs and verifies. Fine while this API is the only issuer and the only verifier.
    private readonly SigningCredentials _signingCredentials =
        new(new SymmetricSecurityKey(options.GetSigningKeyBytes()), SecurityAlgorithms.HmacSha256);

    public AccessToken CreateAccessToken(User user)
    {
        var now = timeProvider.GetUtcNow();
        var expiresAt = now.AddMinutes(options.AccessTokenMinutes);

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = options.Issuer,
            Audience = options.Audience,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expiresAt.UtcDateTime,
            SigningCredentials = _signingCredentials,
            // Only identifiers and the role: the token is readable by anyone who holds it (signed, not encrypted).
            Claims = new Dictionary<string, object>
            {
                [FinPulseClaimTypes.UserId] = user.Id.ToString(),
                [FinPulseClaimTypes.Email] = user.Email,
                [FinPulseClaimTypes.CompanyId] = user.CompanyId.ToString(),
                [FinPulseClaimTypes.Role] = user.Role.ToString(),
                [JwtRegisteredClaimNames.Jti] = Guid.NewGuid().ToString(),
            },
        };

        return new AccessToken(_handler.CreateToken(descriptor), expiresAt);
    }

    public NewRefreshToken CreateRefreshToken()
    {
        // 32 bytes from the OS CSPRNG = 256 bits: cannot be guessed, so it needs no signature and carries no data.
        var token = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
        var expiresAt = timeProvider.GetUtcNow().AddDays(options.RefreshTokenDays);

        return new NewRefreshToken(token, HashRefreshToken(token), expiresAt);
    }

    // A fast hash is enough here: unlike passwords, a 256-bit random value cannot be brute-forced from its hash.
    public string HashRefreshToken(string refreshToken) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(refreshToken)));
}
