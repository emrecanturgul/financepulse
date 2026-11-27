using System.Diagnostics;
using System.Net;
using FinPulse.Application.Abstractions.Authentication;
using FinPulse.DemoData.Generation;
using FinPulse.DemoData.Seeding;
using FinPulse.Infrastructure.Persistence;
using FinPulse.IntegrationTests.DemoData;
using FinPulse.IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using static FinPulse.IntegrationTests.Infrastructure.AuthApi;

namespace FinPulse.IntegrationTests.Security;

// Findings S-5 to S-7 from the second security review (company endpoints, rates, demo seeder).
// A skipped test is a confirmed finding that still fails; the fix turns it green, then the Skip goes.
public sealed class SecondReviewFindingTests(ApiFactory factory) : IAsyncLifetime
{
    // Nothing listens on port 1, so even a seeder that ignores its guard cannot write anywhere.
    private const string UnreachableDatabase = "Host=127.0.0.1;Port=1;Database=none;Username=none;Password=none;Timeout=2";

    private readonly HttpClient _client = factory.CreateApiClient();
    private readonly string _workDirectory = Path.Combine(Path.GetTempPath(), "finpulse-tests", $"seeder-{Guid.NewGuid():N}");

    public async ValueTask InitializeAsync()
    {
        Directory.CreateDirectory(_workDirectory);
        await DemoDb.DeleteAsync(factory);
    }

    public async ValueTask DisposeAsync()
    {
        await DemoDb.DeleteAsync(factory);
        Directory.Delete(_workDirectory, recursive: true);
    }

    // Runs the real console seeder (copied next to the tests by the project reference) with a controlled environment.
    private async Task<(int ExitCode, string Error)> RunSeederAsync(string? environment)
    {
        var start = new ProcessStartInfo(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet")
        {
            WorkingDirectory = _workDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "FinPulse.DemoData.dll"));
        start.ArgumentList.Add("--labels");
        start.ArgumentList.Add(Path.Combine(_workDirectory, "labels.json"));
        start.Environment.Remove("DOTNET_ENVIRONMENT");
        start.Environment.Remove("ASPNETCORE_ENVIRONMENT");
        if (environment is not null)
            start.Environment["DOTNET_ENVIRONMENT"] = environment;
        // Environment variables override user-secrets, so the developer's real database is never reached.
        start.Environment["ConnectionStrings__FinPulse"] = UnreachableDatabase;

        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        try
        {
            await process.WaitForExitAsync(timeout.Token);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            throw;
        }

        await output;
        return (process.ExitCode, await error);
    }

    [Fact]
    public async Task Seeder_refuses_to_run_in_production()
    {
        var (exitCode, error) = await RunSeederAsync("Production");

        Assert.Equal(1, exitCode);
        Assert.Contains("Refusing to seed demo data", error);
    }

    [Fact(Skip = "Security finding S-5")]
    public async Task S5_seeder_refuses_when_no_environment_is_set()
    {
        // ASP.NET Core treats a missing environment as Production; the seeder treats it as "not production".
        var (exitCode, error) = await RunSeederAsync(environment: null);

        Assert.Equal(1, exitCode);
        Assert.Contains("Refusing to seed demo data", error);
    }

    [Fact(Skip = "Security finding S-6")]
    public async Task S6_a_stranger_company_named_like_the_demo_does_not_block_seeding()
    {
        using (var register = await PostRegisterAsync(_client, NewEmail("squatter"), companyName: DemoSeeder.CompanyName))
            Assert.Equal(HttpStatusCode.Created, register.StatusCode);

        await using var scope = factory.Services.CreateAsyncScope();
        var seeder = new DemoSeeder(
            scope.ServiceProvider.GetRequiredService<AppDbContext>(),
            scope.ServiceProvider.GetRequiredService<IPasswordHasher>());
        var settings = new SeedSettings(new DemoDataOptions { Start = new DateOnly(2025, 1, 1), End = new DateOnly(2025, 12, 31) }, 35m, Replace: false);

        var result = await seeder.SeedAsync(settings, CancellationToken.None);

        Assert.True(result.TransactionCount > 0);
    }

    [Theory(Skip = "Security finding S-7")]
    [InlineData("١٢٣٤٥٦٧٨٩٠")]   // Arabic-Indic digits
    [InlineData("１２３４５６７８９０")]   // full-width digits, look like a real VKN on screen
    public async Task S7_tax_number_accepts_only_ascii_digits(string taxNumber)
    {
        var manager = await RegisterAsync(_client);

        using var response = await _client.SendAsync(Request(HttpMethod.Put, "/api/companies/me",
            new { name = "Vergi Testi", taxNumber }, manager.AccessToken));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
