using System.Net;
using System.Security.Cryptography;
using System.Text;
using FinPulse.Application;
using FinPulse.Application.Abstractions.ExchangeRates;
using FinPulse.Domain.ValueObjects;
using FinPulse.Infrastructure;
using FinPulse.Infrastructure.Authentication;
using FinPulse.Infrastructure.ExchangeRates;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;

namespace FinPulse.UnitTests.Infrastructure;

// Resolved through the real registration with only the primary HTTP handler replaced, like the CPI source tests.
public sealed class EvdsExchangeRateSourceTests
{
    // Shape copied from a live EVDS3 answer (2026-11-28): string values, dd-MM-yyyy dates, null on unpublished days.
    private const string Sample = """
        {"totalCount":3,"items":[
          {"Tarih":"20-11-2026","TP_DK_USD_A_YTL":"50.37860000","TP_DK_USD_S_YTL":"50.46940000","UNIXTIME":{"$numberLong":"1795122000"}},
          {"Tarih":"21-11-2026","TP_DK_USD_A_YTL":"50.41000000","TP_DK_USD_S_YTL":"50.50100000","UNIXTIME":{"$numberLong":"1795208400"}},
          {"Tarih":"22-11-2026","TP_DK_USD_A_YTL":null,"TP_DK_USD_S_YTL":null,"UNIXTIME":{"$numberLong":"1795294800"}}
        ]}
        """;

    private static (IExchangeRateSource Source, FakeHandler Handler) Create()
    {
        var handler = new FakeHandler(Sample);
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddApplication();
        services.AddInfrastructure("Host=unused;Database=unused", new JwtOptions
        {
            Issuer = "test",
            Audience = "test",
            SigningKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
        }, new EvdsOptions { ApiKey = "test-key" });
        services.ConfigureAll<HttpClientFactoryOptions>(options =>
            options.HttpMessageHandlerBuilderActions.Add(builder => builder.PrimaryHandler = handler));

        return (services.BuildServiceProvider().GetRequiredService<IExchangeRateSource>(), handler);
    }

    [Fact]
    public async Task Requests_the_series_right_after_the_base_path()
    {
        var (source, handler) = Create();

        await source.GetRatesAsync(CurrencyCode.USD, new DateOnly(2026, 11, 20), new DateOnly(2026, 11, 22), CancellationToken.None);

        var uri = Assert.Single(handler.Requests);
        // An extra "service/evds/" segment answered 404 HTML in the live check; this was broken since the client was added.
        Assert.StartsWith("https://evds3.tcmb.gov.tr/igmevdsms-dis/series=TP.DK.USD.A.YTL-TP.DK.USD.S.YTL&", uri.AbsoluteUri);
    }

    [Fact]
    public async Task Parses_a_live_shaped_answer_and_skips_unpublished_days()
    {
        var (source, _) = Create();

        var rates = await source.GetRatesAsync(CurrencyCode.USD, new DateOnly(2026, 11, 20), new DateOnly(2026, 11, 22), CancellationToken.None);

        Assert.Equal(
            [
                new SourceRate(new DateOnly(2026, 11, 20), 50.3786m, 50.4694m),
                new SourceRate(new DateOnly(2026, 11, 21), 50.41m, 50.501m),
            ],
            rates);
    }

    private sealed class FakeHandler(string body) : HttpMessageHandler
    {
        private readonly List<Uri> _requests = [];

        public IReadOnlyList<Uri> Requests => _requests;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            _requests.Add(request.RequestUri!);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json"),
            });
        }
    }
}
