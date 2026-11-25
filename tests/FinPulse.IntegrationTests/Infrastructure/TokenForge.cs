using System.Security.Cryptography;
using System.Text;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace FinPulse.IntegrationTests.Infrastructure;

// Builds tokens the way an attacker would, to prove the API rejects every variant it did not issue.
public static class TokenForge
{
    public static string Create(
        byte[] signingKey,
        IDictionary<string, object> claims,
        string issuer = ApiFactory.Issuer,
        string audience = ApiFactory.Audience,
        DateTime? notBefore = null,
        DateTime? expires = null,
        string algorithm = SecurityAlgorithms.HmacSha256)
    {
        var now = DateTime.UtcNow;
        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = audience,
            IssuedAt = notBefore ?? now,
            NotBefore = notBefore ?? now,
            Expires = expires ?? now.AddMinutes(15),
            Claims = claims,
            SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(signingKey), algorithm),
        });
    }

    public static Dictionary<string, object> ClaimsFor(Session session, string role) => new()
    {
        ["sub"] = session.UserId.ToString(),
        ["email"] = session.Email,
        ["company_id"] = session.CompanyId.ToString(),
        ["role"] = role,
        ["jti"] = Guid.NewGuid().ToString(),
    };

    public static byte[] RandomKey() => RandomNumberGenerator.GetBytes(64);

    // Header {"alg":"none"} with the given payload and an empty signature.
    public static string Unsigned(IDictionary<string, object> claims)
    {
        var now = DateTimeOffset.UtcNow;
        var payload = new Dictionary<string, object>(claims)
        {
            ["iss"] = ApiFactory.Issuer,
            ["aud"] = ApiFactory.Audience,
            ["nbf"] = now.ToUnixTimeSeconds(),
            ["exp"] = now.AddMinutes(15).ToUnixTimeSeconds(),
        };
        return Base64UrlEncoder.Encode("{\"alg\":\"none\",\"typ\":\"JWT\"}") + "." +
               Base64UrlEncoder.Encode(System.Text.Json.JsonSerializer.Serialize(payload)) + ".";
    }

    // Keeps header and signature but swaps the payload, e.g. a viewer promoting itself to manager.
    public static string WithPayload(string token, IDictionary<string, object> claims)
    {
        var parts = token.Split('.');
        var original = new JsonWebToken(token);
        var payload = new Dictionary<string, object>(claims)
        {
            ["iss"] = original.Issuer,
            ["aud"] = original.Audiences.First(),
            ["nbf"] = new DateTimeOffset(original.ValidFrom).ToUnixTimeSeconds(),
            ["exp"] = new DateTimeOffset(original.ValidTo).ToUnixTimeSeconds(),
        };
        return parts[0] + "." + Base64UrlEncoder.Encode(Encoding.UTF8.GetString(
            System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(payload))) + "." + parts[2];
    }
}
