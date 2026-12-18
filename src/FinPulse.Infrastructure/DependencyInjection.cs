using FinPulse.Application.Abstractions;
using FinPulse.Application.Abstractions.Authentication;
using FinPulse.Application.Abstractions.ExchangeRates;
using FinPulse.Application.Abstractions.Inflation;
using FinPulse.Infrastructure.Authentication;
using FinPulse.Infrastructure.Caching;
using FinPulse.Infrastructure.ExchangeRates;
using FinPulse.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Http.Resilience;
using StackExchange.Redis;

namespace FinPulse.Infrastructure;

public static class DependencyInjection
{
    // Takes values, not IConfiguration, so Infrastructure does not care where they are stored.
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        string connectionString,
        JwtOptions jwtOptions,
        EvdsOptions? evdsOptions = null,
        ExchangeRatesOptions? ratesOptions = null,
        string? redisConnectionString = null,
        bool demoTickAllowed = false)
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

        ratesOptions ??= new ExchangeRatesOptions();
        ratesOptions.Validate(demoTickAllowed);
        services.AddSingleton(ratesOptions);

        AddExchangeRateSource(services, evdsOptions ?? new EvdsOptions(), ratesOptions);
        AddCurrentRateCache(services, redisConnectionString);

        if (ratesOptions.BackgroundRefreshEnabled)
        {
            services.AddHostedService<ExchangeRateRefreshService>();
            services.AddHostedService<CpiRefreshService>();

            // TCMB publishes once a day, so a live demo needs simulated movement; real sources are never touched.
            if (ratesOptions.Source == ExchangeRateSourceKind.Simulated && ratesOptions.DemoTickSeconds > 0)
                services.AddHostedService<DemoRateTickerService>();
        }

        // Options are bound by the host (Security:LoginThrottle); defaults apply when the section is missing.
        services.AddMemoryCache();
        services.AddSingleton<ILoginThrottle, MemoryLoginThrottle>();


        return services;
    }

    private static void AddExchangeRateSource(IServiceCollection services, EvdsOptions options, ExchangeRatesOptions ratesOptions)
    {
        // CPI has no simulation, so the EVDS options and the CPI client exist in every environment; without an API key the CPI job just skips.
        services.AddSingleton(options);
        services.AddHttpClient<ICpiSource, EvdsCpiSource>(client => client.BaseAddress = new Uri(options.BaseUrl))
            .AddStandardResilienceHandler(ConfigureEvdsResilience);

        if (ratesOptions.Source == ExchangeRateSourceKind.Simulated)
        {
            services.AddSingleton<IExchangeRateSource, SimulatedExchangeRateSource>();
            return;
        }

        services.AddHttpClient<IExchangeRateSource, EvdsExchangeRateSource>(client => client.BaseAddress = new Uri(options.BaseUrl))
            .AddStandardResilienceHandler(ConfigureEvdsResilience);
    }

    // Standard pipeline: retry with exponential backoff and jitter, per-attempt and total timeouts, circuit breaker.
    private static void ConfigureEvdsResilience(HttpStandardResilienceOptions resilience)
    {
        resilience.Retry.MaxRetryAttempts = 3;
        resilience.Retry.Delay = TimeSpan.FromSeconds(2);
        resilience.AttemptTimeout.Timeout = TimeSpan.FromSeconds(20);
        // Must cover all attempts plus backoff, otherwise the total timeout would cut retries short.
        resilience.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(90);
        // Validation requires the sampling window to be at least twice the attempt timeout.
        resilience.CircuitBreaker.SamplingDuration = TimeSpan.FromSeconds(60);
    }

    private static void AddCurrentRateCache(IServiceCollection services, string? redisConnectionString)
    {
        if (string.IsNullOrWhiteSpace(redisConnectionString))
        {
            services.AddSingleton<ICurrentRateCache, NoCurrentRateCache>();
            return;
        }

        services.AddStackExchangeRedisCache(options =>
        {
            // Our own key prefix, so another app on a shared Redis cannot overwrite (or read) FinPulse entries by accident.
            options.InstanceName = "finpulse:";
            var configuration = ConfigurationOptions.Parse(redisConnectionString);
            // Do not fail startup when Redis is down, and give up quickly so requests fall back to PostgreSQL.
            configuration.AbortOnConnectFail = false;
            configuration.ConnectTimeout = 2000;
            configuration.SyncTimeout = 1000;
            configuration.AsyncTimeout = 1000;
            options.ConfigurationOptions = configuration;
        });
        services.AddSingleton<ICurrentRateCache, RedisCurrentRateCache>();
    }
}
