using System.Globalization;
using System.Text.Json;
using FinPulse.Application.Exceptions;
using Microsoft.Extensions.Logging;

namespace FinPulse.Infrastructure.ExchangeRates;

// The HTTP part every EVDS call shares: key header, status and content-type checks, mapping failures to ExternalServiceException.
internal static class EvdsHttp
{
    // `what` only labels log lines (for example "USD 2026-01-01..2026-02-01"); it never contains the key.
    public static async Task<string> GetJsonAsync(
        HttpClient httpClient, EvdsOptions options, string relativeUrl, string what, ILogger logger, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(options.ApiKey))
            throw new ExternalServiceException("TCMB EVDS anahtarı yapılandırılmamış (Evds:ApiKey).");

        using var request = new HttpRequestMessage(HttpMethod.Get, relativeUrl);
        request.Headers.Add("key", options.ApiKey);

        try
        {
            using var response = await httpClient.SendAsync(request, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("EVDS answered {StatusCode} for {What}", (int)response.StatusCode, what);
                throw new ExternalServiceException($"TCMB EVDS hata döndürdü (HTTP {(int)response.StatusCode}).");
            }

            // EVDS can answer 200 with an HTML page (bad key, maintenance), so the content type decides, not the status.
            var mediaType = response.Content.Headers.ContentType?.MediaType;
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            if (mediaType is null || !mediaType.Contains("json", StringComparison.OrdinalIgnoreCase))
            {
                logger.LogWarning("EVDS returned non-JSON content ({MediaType}) for {What}", mediaType, what);
                throw new ExternalServiceException("TCMB EVDS JSON yerine başka bir içerik döndürdü (anahtar geçersiz ya da servis bakımda olabilir).");
            }

            return body;
        }
        catch (HttpRequestException exception)
        {
            logger.LogWarning(exception, "EVDS request failed for {What}", what);
            throw new ExternalServiceException("TCMB EVDS'ye ulaşılamadı.");
        }
        // The resilience timeout surfaces as TaskCanceledException while the caller did not cancel.
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new ExternalServiceException("TCMB EVDS zaman aşımına uğradı.");
        }
    }

    // Values are strings ("32.4567"); an empty string or null means "not published".
    public static decimal? ReadDecimal(JsonElement item, string field)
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
