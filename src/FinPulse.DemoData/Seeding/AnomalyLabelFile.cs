using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace FinPulse.DemoData.Seeding;

// Ground truth lives outside the database on purpose: the production schema stays free of test data.
public static class AnomalyLabelFile
{
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        // Keeps Turkish letters readable instead of \u escapes.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() },
    };

    public static async Task WriteAsync(string path, SeedSettings settings, SeedResult result, CancellationToken ct)
    {
        var file = new
        {
            version = 1,
            seed = settings.Data.Seed,
            companyId = result.CompanyId,
            companyName = DemoSeeder.CompanyName,
            startDate = settings.Data.Start.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            endDate = settings.Data.End.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            anomalies = result.Labels.Select(l => new
            {
                id = l.Label.Id,
                type = l.Label.Type,
                category = l.Label.CategoryName,
                startDate = l.Label.StartDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                endDate = l.Label.EndDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                magnitude = l.Label.Magnitude,
                affectedTransactionCount = l.AffectedTransactionCount,
                transactionIds = l.TransactionIds,
                description = l.Label.Description,
            }),
        };

        var directory = Path.GetDirectoryName(Path.GetFullPath(path));
        if (directory is not null)
            Directory.CreateDirectory(directory);

        await File.WriteAllTextAsync(path, JsonSerializer.Serialize(file, Json), ct);
    }
}
