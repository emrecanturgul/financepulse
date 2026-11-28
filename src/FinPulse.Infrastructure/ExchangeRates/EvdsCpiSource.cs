using System.Globalization;
using System.Text.Json;
using FinPulse.Application.Abstractions.Inflation;
using FinPulse.Application.Exceptions;
using FinPulse.Application.Features.Inflation;
using Microsoft.Extensions.Logging;

namespace FinPulse.Infrastructure.ExchangeRates;

// Monthly CPI (TÜİK, 2025=100) from the same EVDS endpoint and key as the exchange rates.
internal sealed class EvdsCpiSource(HttpClient httpClient, EvdsOptions options, ILogger<EvdsCpiSource> logger) : ICpiSource
{
    private const string DateFormat = "dd-MM-yyyy";

    public string Name => "TCMB EVDS";

    public string SeriesCode => CpiSeries.Turkey;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(options.ApiKey);

    public async Task<IReadOnlyList<SourceCpi>> GetMonthlyAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        var url = $"service/evds/series={SeriesCode}"
            + $"&startDate={from.ToString(DateFormat, CultureInfo.InvariantCulture)}"
            + $"&endDate={to.ToString(DateFormat, CultureInfo.InvariantCulture)}&type=json";

        var body = await EvdsHttp.GetJsonAsync(httpClient, options, url, $"CPI {from:yyyy-MM}..{to:yyyy-MM}", logger, cancellationToken);

        return Parse(body, SeriesCode);
    }

    private static List<SourceCpi> Parse(string body, string seriesCode)
    {
        var valueField = seriesCode.Replace('.', '_');

        try
        {
            using var document = JsonDocument.Parse(body);

            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty("items", out var items)
                || items.ValueKind != JsonValueKind.Array)
                throw new ExternalServiceException("TCMB EVDS yanıtı beklenen biçimde değil.");

            var values = new List<SourceCpi>();
            foreach (var item in items.EnumerateArray())
            {
                var value = EvdsHttp.ReadDecimal(item, valueField);

                // A month that is not published yet comes back empty: nothing to store.
                if (value is null)
                    continue;

                if (!item.TryGetProperty("Tarih", out var dateElement) || !TryParseMonth(dateElement.GetString(), out var month))
                    throw new ExternalServiceException("TCMB EVDS yanıtında geçersiz tarih var.");

                if (value <= 0)
                    throw new ExternalServiceException($"TCMB EVDS geçersiz TÜFE değeri döndürdü ({month:yyyy-MM}).");

                values.Add(new SourceCpi(month, value.Value));
            }

            return values;
        }
        catch (JsonException)
        {
            throw new ExternalServiceException("TCMB EVDS yanıtı okunamadı.");
        }
    }

    // Monthly series label the period "2026-1" (year-month, no zero padding); a full dd-MM-yyyy date is accepted as a fallback.
    private static bool TryParseMonth(string? text, out DateOnly month)
    {
        month = default;
        if (string.IsNullOrWhiteSpace(text))
            return false;

        if (DateOnly.TryParseExact(text, ["yyyy-M", "yyyy-MM"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)
            || DateOnly.TryParseExact(text, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out parsed))
        {
            month = new DateOnly(parsed.Year, parsed.Month, 1);
            return true;
        }

        return false;
    }
}
