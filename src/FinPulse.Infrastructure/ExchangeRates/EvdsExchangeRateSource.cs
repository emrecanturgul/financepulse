using System.Globalization;
using System.Text.Json;
using FinPulse.Application.Abstractions.ExchangeRates;
using FinPulse.Application.Exceptions;
using FinPulse.Domain.ValueObjects;
using Microsoft.Extensions.Logging;

namespace FinPulse.Infrastructure.ExchangeRates;

// Typed HttpClient for TCMB EVDS. Resilience (retry, timeout) is attached where the client is registered.
internal sealed class EvdsExchangeRateSource(HttpClient httpClient, EvdsOptions options, ILogger<EvdsExchangeRateSource> logger)
    : IExchangeRateSource
{
    private const string DateFormat = "dd-MM-yyyy";

    public string Name => "TCMB EVDS";

    public async Task<IReadOnlyList<SourceRate>> GetRatesAsync(
        CurrencyCode currency, DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        if (currency == CurrencyCode.TRY)
            throw new ArgumentException("TRY has no exchange rate.", nameof(currency));

        if (string.IsNullOrWhiteSpace(options.ApiKey))
            throw new ExternalServiceException("TCMB EVDS anahtarı yapılandırılmamış (Evds:ApiKey).");

        // A = buying (alış), S = selling (satış). In the response, dots in field names become underscores.
        var buyingSeries = $"TP.DK.{currency}.A.YTL";
        var sellingSeries = $"TP.DK.{currency}.S.YTL";

        var url = $"service/evds/series={buyingSeries}-{sellingSeries}"
            + $"&startDate={from.ToString(DateFormat, CultureInfo.InvariantCulture)}"
            + $"&endDate={to.ToString(DateFormat, CultureInfo.InvariantCulture)}&type=json";

        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Add("key", options.ApiKey);

        string body;
        try
        {
            using var response = await httpClient.SendAsync(request, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("EVDS answered {StatusCode} for {Currency} {From}..{To}", (int)response.StatusCode, currency, from, to);
                throw new ExternalServiceException($"TCMB EVDS hata döndürdü (HTTP {(int)response.StatusCode}).");
            }

            // EVDS can answer 200 with an HTML page (bad key, maintenance), so the content type decides, not the status.
            var mediaType = response.Content.Headers.ContentType?.MediaType;
            body = await response.Content.ReadAsStringAsync(cancellationToken);
            if (mediaType is null || !mediaType.Contains("json", StringComparison.OrdinalIgnoreCase))
            {
                logger.LogWarning("EVDS returned non-JSON content ({MediaType}) for {Currency}", mediaType, currency);
                throw new ExternalServiceException("TCMB EVDS JSON yerine başka bir içerik döndürdü (anahtar geçersiz ya da servis bakımda olabilir).");
            }
        }
        catch (HttpRequestException exception)
        {
            logger.LogWarning(exception, "EVDS request failed for {Currency}", currency);
            throw new ExternalServiceException("TCMB EVDS'ye ulaşılamadı.");
        }
        // The resilience timeout surfaces as TaskCanceledException while the caller did not cancel.
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new ExternalServiceException("TCMB EVDS zaman aşımına uğradı.");
        }

        return Parse(body, buyingSeries, sellingSeries);
    }

    private static List<SourceRate> Parse(string body, string buyingSeries, string sellingSeries)
    {
        var buyingField = buyingSeries.Replace('.', '_');
        var sellingField = sellingSeries.Replace('.', '_');

        try
        {
            using var document = JsonDocument.Parse(body);

            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty("items", out var items)
                || items.ValueKind != JsonValueKind.Array)
                throw new ExternalServiceException("TCMB EVDS yanıtı beklenen biçimde değil.");

            var rates = new List<SourceRate>();
            foreach (var item in items.EnumerateArray())
            {
                var buying = ReadDecimal(item, buyingField);
                var selling = ReadDecimal(item, sellingField);

                // Weekends and holidays come back empty: nothing was published, so nothing is stored.
                if (buying is null || selling is null)
                    continue;

                if (!item.TryGetProperty("Tarih", out var dateElement)
                    || !DateOnly.TryParseExact(dateElement.GetString(), DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                    throw new ExternalServiceException("TCMB EVDS yanıtında geçersiz tarih var.");

                // Selling below buying means the A/S columns are mixed up; fail loudly instead of storing wrong data.
                if (buying <= 0 || selling < buying)
                    throw new ExternalServiceException($"TCMB EVDS tutarsız kur döndürdü ({date:yyyy-MM-dd}).");

                rates.Add(new SourceRate(date, buying.Value, selling.Value));
            }

            return rates;
        }
        catch (JsonException)
        {
            throw new ExternalServiceException("TCMB EVDS yanıtı okunamadı.");
        }
    }

    // Values are strings ("32.4567"); an empty string or null means "not published".
    private static decimal? ReadDecimal(JsonElement item, string field)
    {
        if (!item.TryGetProperty(field, out var element))
            return null;

        switch (element.ValueKind)
        {
            case JsonValueKind.Number:
                return element.GetDecimal();
            case JsonValueKind.String:
                var text = element.GetString();
                if (string.IsNullOrWhiteSpace(text))
                    return null;
                return decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var value)
                    ? value
                    : throw new ExternalServiceException("TCMB EVDS yanıtında geçersiz sayı var.");
            default:
                return null;
        }
    }
}
