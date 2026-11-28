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

        // A = buying (alış), S = selling (satış). In the response, dots in field names become underscores.
        var buyingSeries = $"TP.DK.{currency}.A.YTL";
        var sellingSeries = $"TP.DK.{currency}.S.YTL";

        var url = $"service/evds/series={buyingSeries}-{sellingSeries}"
            + $"&startDate={from.ToString(DateFormat, CultureInfo.InvariantCulture)}"
            + $"&endDate={to.ToString(DateFormat, CultureInfo.InvariantCulture)}&type=json";

        var body = await EvdsHttp.GetJsonAsync(httpClient, options, url, $"{currency} {from}..{to}", logger, cancellationToken);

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
                var buying = EvdsHttp.ReadDecimal(item, buyingField);
                var selling = EvdsHttp.ReadDecimal(item, sellingField);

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
}
