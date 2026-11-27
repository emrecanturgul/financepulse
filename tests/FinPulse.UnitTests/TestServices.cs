using System.Security.Cryptography;
using FinPulse.Application;
using FinPulse.Infrastructure;
using FinPulse.Infrastructure.Authentication;
using FinPulse.Infrastructure.ExchangeRates;
using Microsoft.Extensions.DependencyInjection;

namespace FinPulse.UnitTests;

// Validators, the hasher and the token provider are internal; resolving them through the real registrations
// tests them as the API uses them and needs no InternalsVisibleTo in production code.
internal static class TestServices
{
    public static JwtOptions CreateJwtOptions(int accessTokenMinutes = 15, int refreshTokenDays = 7) => new()
    {
        Issuer = "FinPulse.Api",
        Audience = "FinPulse.Client",
        SigningKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64)),
        AccessTokenMinutes = accessTokenMinutes,
        RefreshTokenDays = refreshTokenDays,
    };

    public static ServiceProvider Build(
        TimeProvider? timeProvider = null,
        JwtOptions? jwtOptions = null,
        ExchangeRatesOptions? ratesOptions = null,
        string? redisConnectionString = null,
        Action<IServiceCollection>? overrides = null)
    {
        var services = new ServiceCollection();
        services.AddLogging();

        // Registered first: AddInfrastructure uses TryAdd, so this fake wins over TimeProvider.System.
        if (timeProvider is not null)
            services.AddSingleton(timeProvider);

        services.AddApplication();
        // The connection string is never opened here; no test in this project touches the database.
        services.AddInfrastructure("Host=unused;Database=unused", jwtOptions ?? CreateJwtOptions(),
            ratesOptions: ratesOptions, redisConnectionString: redisConnectionString);

        // Last registration wins, so a fake registered here replaces the real service.
        overrides?.Invoke(services);

        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
    }
}

// Minimal controllable clock; avoids an extra package for a fake TimeProvider.
internal sealed class ManualTimeProvider(DateTimeOffset start) : TimeProvider
{
    private DateTimeOffset _now = start;

    public override DateTimeOffset GetUtcNow() => _now;

    public void Advance(TimeSpan by) => _now += by;
}
