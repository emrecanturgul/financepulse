namespace FinPulse.Infrastructure.Authentication;

// Issuer, audience and lifetime come from appsettings; SigningKey only from user-secrets or an environment variable.
public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Issuer { get; init; } = "";
    public string Audience { get; init; } = "";

    // Base64 text of random bytes. HS256 needs at least 32 bytes (256 bits) or the signature is weaker than the algorithm.
    public string SigningKey { get; init; } = "";

    // Short on purpose: a stolen access token is useful only briefly; the refresh token (task 32) renews it.
    public int AccessTokenMinutes { get; init; } = 15;

    // How long a user stays signed in without typing the password; rotation renews it on every refresh.
    public int RefreshTokenDays { get; init; } = 7;

    public byte[] GetSigningKeyBytes() => Convert.FromBase64String(SigningKey);

    // Called at startup so a misconfigured key fails the app immediately, not on the first login.
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Issuer) || string.IsNullOrWhiteSpace(Audience))
            throw new InvalidOperationException("Jwt:Issuer and Jwt:Audience must be set.");

        if (AccessTokenMinutes <= 0 || RefreshTokenDays <= 0)
            throw new InvalidOperationException("Jwt:AccessTokenMinutes and Jwt:RefreshTokenDays must be positive.");

        byte[] key;
        try
        {
            key = GetSigningKeyBytes();
        }
        catch (FormatException)
        {
            throw new InvalidOperationException("Jwt:SigningKey must be Base64. Set it with dotnet user-secrets.");
        }

        if (key.Length < 32)
            throw new InvalidOperationException("Jwt:SigningKey must be at least 32 bytes. Set it with dotnet user-secrets.");
    }
}
