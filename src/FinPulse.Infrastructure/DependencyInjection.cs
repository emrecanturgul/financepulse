using FinPulse.Application.Abstractions;
using FinPulse.Application.Abstractions.Authentication;
using FinPulse.Application.Abstractions.ExchangeRates;
using FinPulse.Infrastructure.Authentication;
using FinPulse.Infrastructure.ExchangeRates;
using FinPulse.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace FinPulse.Infrastructure;

public static class DependencyInjection
{
    // Takes values, not IConfiguration, so Infrastructure does not care where they are stored.
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        string connectionString,
        JwtOptions jwtOptions,
        EvdsOptions? evdsOptions = null)
    {
        jwtOptions.Validate();

        services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString));

        // Same scoped instance as AppDbContext, so changes made through the interface are saved together.
        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<AppDbContext>());

        // Handlers ask TimeProvider for "now" instead of DateTime.UtcNow, so tests can freeze the clock.
        services.TryAddSingleton(TimeProvider.System);

        // Stateless and thread-safe, so one instance serves every request.
        services.AddSingleton<IPasswordHasher, IdentityPasswordHasher>();
        services.AddSingleton(jwtOptions);
        services.AddSingleton<ITokenProvider, JwtTokenProvider>();

        // Options are bound by the host (Security:LoginThrottle); defaults apply when the section is missing.
        services.AddMemoryCache();
        services.AddSingleton<ILoginThrottle, MemoryLoginThrottle>();

        AddEvds(services, evdsOptions ?? new EvdsOptions());

        return services;
    }

    private static void AddEvds(IServiceCollection services, EvdsOptions options)
    {
        services.AddSingleton(options);

        services.AddHttpClient<IExchangeRateSource, EvdsExchangeRateSource>(client => client.BaseAddress = new Uri(options.BaseUrl))
            // Standard pipeline: retry with exponential backoff and jitter, per-attempt and total timeouts, circuit breaker.
            .AddStandardResilienceHandler(resilience =>
            {
                resilience.Retry.MaxRetryAttempts = 3;
                resilience.Retry.Delay = TimeSpan.FromSeconds(2);
                resilience.AttemptTimeout.Timeout = TimeSpan.FromSeconds(20);
                // Must cover all attempts plus backoff, otherwise the total timeout would cut retries short.
                resilience.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(90);
                // Validation requires the sampling window to be at least twice the attempt timeout.
                resilience.CircuitBreaker.SamplingDuration = TimeSpan.FromSeconds(60);
            });
    }
}
