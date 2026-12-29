using System.Globalization;
using System.Security.Cryptography;
using FinPulse.Application.Abstractions.Authentication;
using FinPulse.DemoData.Generation;
using FinPulse.DemoData.Seeding;
using FinPulse.Infrastructure;
using FinPulse.Infrastructure.Authentication;
using FinPulse.Infrastructure.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

// Usage: dotnet run --project src/FinPulse.DemoData -- [--replace] [--seed N] [--start yyyy-MM-dd] [--end yyyy-MM-dd]
//        [--fallback-usd-rate 35.00] [--labels path]
var options = ParseArgs(args);
if (options is null)
    return 1;

// A missing variable means Production, as in ASP.NET Core; production servers often leave it unset (security finding S-5).
var environment = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT")
    ?? Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT")
    ?? "Production";
if (!string.Equals(environment, "Development", StringComparison.OrdinalIgnoreCase))
{
    Console.Error.WriteLine($"Refusing to seed demo data outside Development (environment: {environment}).");
    return 1;
}

var configuration = new ConfigurationBuilder()
    .AddUserSecrets(typeof(DemoDataGenerator).Assembly, optional: true)
    .AddEnvironmentVariables()
    .Build();

var connectionString = configuration.GetConnectionString("FinPulse");
if (string.IsNullOrWhiteSpace(connectionString))
{
    Console.Error.WriteLine("Connection string 'FinPulse' is missing. Set it with dotnet user-secrets.");
    return 1;
}

// The seeder never issues tokens, so a throwaway signing key satisfies the option validation.
var jwt = new JwtOptions
{
    Issuer = "demo-seeder",
    Audience = "demo-seeder",
    SigningKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
};

var services = new ServiceCollection();
services.AddInfrastructure(connectionString, jwt);
await using var provider = services.BuildServiceProvider();
await using var scope = provider.CreateAsyncScope();

var seeder = new DemoSeeder(
    scope.ServiceProvider.GetRequiredService<AppDbContext>(),
    scope.ServiceProvider.GetRequiredService<IPasswordHasher>());

try
{
    var result = await seeder.SeedAsync(options.Settings, CancellationToken.None);
    await AnomalyLabelFile.WriteAsync(options.LabelsPath, options.Settings, result, CancellationToken.None);

    Console.WriteLine($"Company:      {DemoSeeder.CompanyName} ({result.CompanyId})");
    Console.WriteLine($"Transactions: {result.TransactionCount}   FX positions: {result.FxPositionCount}");
    Console.WriteLine($"Plans:        {result.PlannedFlowCount} planned cash flows   {result.BudgetCount} budgets");
    Console.WriteLine($"Invoices:     {result.PaidInvoiceCount} paid, {result.OpenInvoiceCount} open   {result.CustomerCount} customers");
    Console.WriteLine($"Labels:       {Path.GetFullPath(options.LabelsPath)} ({result.Labels.Count} anomalies)");
    if (result.FallbackRateCount > 0)
        Console.WriteLine($"WARNING: {result.FallbackRateCount} USD rows used the constant fallback rate {options.Settings.FallbackUsdRate.ToString(CultureInfo.InvariantCulture)} (no TCMB rate on or before their date).");

    Console.WriteLine();
    Console.WriteLine("Logins (shown once, not stored anywhere):");
    Console.WriteLine($"  Manager: {result.ManagerEmail}  /  {result.ManagerPassword}");
    Console.WriteLine($"  Viewer:  {result.ViewerEmail}  /  {result.ViewerPassword}");
    return 0;
}
catch (InvalidOperationException ex)
{
    Console.Error.WriteLine(ex.Message);
    return 2;
}

static CliOptions? ParseArgs(string[] args)
{
    var data = new DemoDataOptions();
    var replace = false;
    var fallback = 35.00m;
    var labels = "anomaly-labels.json";

    try
    {
        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--replace": replace = true; break;
                case "--seed": data = data with { Seed = int.Parse(args[++i], CultureInfo.InvariantCulture) }; break;
                case "--start": data = data with { Start = DateOnly.ParseExact(args[++i], "yyyy-MM-dd", CultureInfo.InvariantCulture) }; break;
                case "--end": data = data with { End = DateOnly.ParseExact(args[++i], "yyyy-MM-dd", CultureInfo.InvariantCulture) }; break;
                case "--fallback-usd-rate": fallback = decimal.Parse(args[++i], CultureInfo.InvariantCulture); break;
                case "--labels": labels = args[++i]; break;
                default: throw new ArgumentException($"Unknown argument '{args[i]}'.");
            }
        }
    }
    catch (Exception ex) when (ex is ArgumentException or FormatException or IndexOutOfRangeException)
    {
        Console.Error.WriteLine($"Invalid arguments: {ex.Message}");
        return null;
    }

    return new CliOptions(new SeedSettings(data, fallback, replace), labels);
}

internal sealed record CliOptions(SeedSettings Settings, string LabelsPath);
