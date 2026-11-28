using System.Security.Cryptography;
using FinPulse.Application.Abstractions.Realtime;
using FinPulse.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

[assembly: AssemblyFixture(typeof(FinPulse.IntegrationTests.Infrastructure.ApiFactory))]
// One shared host and database; the clock offset used by expiry tests must not leak into a parallel test.
[assembly: Xunit.v3.Parallelization(Mode = Xunit.Sdk.ParallelMode.None)]

namespace FinPulse.IntegrationTests.Infrastructure;

// One API host per test run: Program.cs freezes Serilog's static bootstrap logger, which can happen only once per process.
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    // Same image as docker-compose.yml, so tests run against the PostgreSQL version the app uses.
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:18-alpine")
        .Build();

    private readonly string _logDirectory = Path.Combine(Path.GetTempPath(), "finpulse-tests", Guid.NewGuid().ToString("N"));

    // Generated per run: tests never need user-secrets and no key is ever committed.
    public byte[] SigningKey { get; } = RandomNumberGenerator.GetBytes(64);

    public const string Issuer = "FinPulse.Api";
    public const string Audience = "FinPulse.Client";

    public ShiftableTimeProvider Clock { get; } = new();

    public string LogDirectory => _logDirectory;

    public TestRealtimeNotifier Notifier => Services.GetRequiredService<TestRealtimeNotifier>();

    // For harnesses that build their own service provider against the same database (background service, seeder).
    public string ConnectionString => _postgres.GetConnectionString();

    public async ValueTask InitializeAsync()
    {
        await _postgres.StartAsync();

        // Same migrations as production, not EnsureCreated, so a broken migration fails the tests.
        await using var scope = Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Not Development: user-secrets are not loaded, and error bodies look like production.
        builder.UseEnvironment("Testing");

        builder.UseSetting("ConnectionStrings:FinPulse", _postgres.GetConnectionString());
        builder.UseSetting("Jwt:SigningKey", Convert.ToBase64String(SigningKey));
        // Every test client shares one TestServer "IP", so the per-IP limit would throttle the suite itself.
        // The per-account login throttle stays at its real defaults and is what S-1 tests.
        builder.UseSetting("Security:AuthRateLimit:PermitLimit", "100000");

        // Read after Build, so a normal configuration source works; log files go to a per-run temp folder.
        builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Serilog:WriteTo:1:Args:path"] = Path.Combine(_logDirectory, "finpulse-.json"),
        }));

        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<TimeProvider>(Clock);

            // Wrap the real SignalR notifier so tests can see and break what the app sends.
            var real = services.Single(d => d.ServiceType == typeof(IRealtimeNotifier));
            services.Remove(real);
            services.AddSingleton(sp => new TestRealtimeNotifier((IRealtimeNotifier)ActivatorUtilities.CreateInstance(sp, real.ImplementationType!)));
            services.AddSingleton<IRealtimeNotifier>(sp => sp.GetRequiredService<TestRealtimeNotifier>());
        });
    }

    public HttpClient CreateApiClient() => CreateClient(new WebApplicationFactoryClientOptions
    {
        // The refresh cookie is Secure, so requests must look like HTTPS; cookies are handled by hand to control replays.
        BaseAddress = new Uri("https://localhost"),
        HandleCookies = false,
        AllowAutoRedirect = false,
    });

    public async Task<T> WithDbAsync<T>(Func<AppDbContext, Task<T>> query)
    {
        await using var scope = Services.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();

        try
        {
            Directory.Delete(_logDirectory, recursive: true);
        }
        catch (IOException)
        {
            // A sink may still hold the file for a moment; a leftover temp folder is harmless.
        }
    }
}

// Real time plus an adjustable offset; unlike a frozen clock it keeps JWT lifetimes valid against the real clock.
public sealed class ShiftableTimeProvider : TimeProvider
{
    public TimeSpan Offset { get; set; }

    public override DateTimeOffset GetUtcNow() => TimeProvider.System.GetUtcNow() + Offset;
}
