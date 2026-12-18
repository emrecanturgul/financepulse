using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using FinPulse.Application;
using FinPulse.Application.Abstractions.Inflation;
using FinPulse.Application.Exceptions;
using FinPulse.Infrastructure;
using FinPulse.Infrastructure.Authentication;
using FinPulse.Infrastructure.ExchangeRates;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;

namespace FinPulse.UnitTests.Infrastructure;

// The source is internal, so it is resolved through the real registration (typed client + resilience) with only the
// primary HTTP handler replaced by a fake that returns hand-written, EVDS-shaped JSON.
public sealed class EvdsCpiSourceTests
{
    // Shape documented in the project notes: dots become underscores, values are strings, monthly dates look like "2026-1".
    private const string Sample = """
        {"totalCount":4,"items":[
          {"Tarih":"2025-12","TP_TUKFIY2025_GENEL":"98.7654","UNIXTIME":{"$numberLong":"1764547200"}},
          {"Tarih":"2026-1","TP_TUKFIY2025_GENEL":"101.2","UNIXTIME":{"$numberLong":"1767225600"}},
          {"Tarih":"2026-2","TP_TUKFIY2025_GENEL":"102.5","UNIXTIME":{"$numberLong":"1769904000"}},
          {"Tarih":"2026-3","TP_TUKFIY2025_GENEL":null,"UNIXTIME":{"$numberLong":"1772323200"}}
        ]}
        """;

    private static (ICpiSource Source, FakeHandler Handler) Create(
        string? apiKey, string body = Sample, string contentType = "application/json", HttpStatusCode status = HttpStatusCode.OK)
    {
        var handler = new FakeHandler(status, body, contentType);
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddApplication();
        services.AddInfrastructure("Host=unused;Database=unused", new JwtOptions
        {
            Issuer = "test",
            Audience = "test",
            SigningKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
        }, new EvdsOptions { ApiKey = apiKey });
        services.ConfigureAll<HttpClientFactoryOptions>(options =>
            options.HttpMessageHandlerBuilderActions.Add(builder => builder.PrimaryHandler = handler));

        return (services.BuildServiceProvider().GetRequiredService<ICpiSource>(), handler);
    }

    [Fact]
    public async Task Parses_monthly_values_to_the_first_day_of_the_month_and_skips_unpublished_months()
    {
        var (source, _) = Create("test-key");

        var values = await source.GetMonthlyAsync(new DateOnly(2025, 12, 1), new DateOnly(2026, 3, 1), CancellationToken.None);

        Assert.Equal(
            [
                new SourceCpi(new DateOnly(2025, 12, 1), 98.7654m),
                new SourceCpi(new DateOnly(2026, 1, 1), 101.2m),
                new SourceCpi(new DateOnly(2026, 2, 1), 102.5m),
            ],
            values);
    }

    [Fact]
    public async Task Decimal_point_is_parsed_with_the_invariant_culture_on_a_Turkish_machine()
    {
        CultureInfo.CurrentCulture = new CultureInfo("tr-TR");
        var (source, _) = Create("test-key");

        var values = await source.GetMonthlyAsync(new DateOnly(2025, 12, 1), new DateOnly(2026, 2, 1), CancellationToken.None);

        Assert.Equal(98.7654m, values[0].Value);
    }

    [Fact]
    public async Task Sends_the_series_and_dd_MM_yyyy_dates_with_the_key_in_a_header_not_the_url()
    {
        var (source, handler) = Create("secret-key-123");

        await source.GetMonthlyAsync(new DateOnly(2025, 12, 1), new DateOnly(2026, 3, 1), CancellationToken.None);

        var request = Assert.Single(handler.Requests);
        Assert.Equal("evds3.tcmb.gov.tr", request.Uri.Host);
        // Parameters follow the base path directly; an extra "service/evds/" segment is a 404 HTML page (checked live).
        Assert.StartsWith("https://evds3.tcmb.gov.tr/igmevdsms-dis/series=TP.TUKFIY2025.GENEL&", request.Uri.AbsoluteUri);
        Assert.Contains("startDate=01-12-2025", request.Uri.AbsoluteUri);
        Assert.Contains("endDate=01-03-2026", request.Uri.AbsoluteUri);
        Assert.Contains("type=json", request.Uri.AbsoluteUri);
        Assert.Equal("secret-key-123", request.Key);
        Assert.DoesNotContain("secret-key-123", request.Uri.AbsoluteUri);
    }

    [Fact]
    public async Task Html_answer_with_status_200_is_rejected()
    {
        var (source, _) = Create("test-key", "<html>login</html>", "text/html");

        await Assert.ThrowsAsync<ExternalServiceException>(() =>
            source.GetMonthlyAsync(new DateOnly(2026, 1, 1), new DateOnly(2026, 2, 1), CancellationToken.None));
    }

    [Theory]
    [InlineData("""{"items":[{"Tarih":"bozuk","TP_TUKFIY2025_GENEL":"100"}]}""")]
    [InlineData("""{"items":[{"Tarih":"2026-1","TP_TUKFIY2025_GENEL":"abc"}]}""")]
    [InlineData("""{"items":[{"Tarih":"2026-1","TP_TUKFIY2025_GENEL":"0"}]}""")]
    [InlineData("""{"veri":[]}""")]
    [InlineData("{ not json")]
    public async Task Malformed_json_answers_are_rejected(string body)
    {
        var (source, _) = Create("test-key", body);

        await Assert.ThrowsAsync<ExternalServiceException>(() =>
            source.GetMonthlyAsync(new DateOnly(2026, 1, 1), new DateOnly(2026, 2, 1), CancellationToken.None));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public async Task Missing_key_is_reported_by_IsConfigured_and_never_calls_EVDS(string? apiKey)
    {
        var (source, handler) = Create(apiKey);

        Assert.False(source.IsConfigured);
        await Assert.ThrowsAsync<ExternalServiceException>(() =>
            source.GetMonthlyAsync(new DateOnly(2026, 1, 1), new DateOnly(2026, 2, 1), CancellationToken.None));
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public void Configured_key_is_reported()
    {
        var (source, _) = Create("test-key");

        Assert.True(source.IsConfigured);
        Assert.Equal("TP.TUKFIY2025.GENEL", source.SeriesCode);
    }

    private sealed record RecordedRequest(Uri Uri, string? Key);

    private sealed class FakeHandler(HttpStatusCode status, string body, string contentType) : HttpMessageHandler
    {
        private readonly List<RecordedRequest> _requests = [];

        public IReadOnlyList<RecordedRequest> Requests => _requests;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            _requests.Add(new RecordedRequest(
                request.RequestUri!,
                request.Headers.TryGetValues("key", out var values) ? values.Single() : null));

            return Task.FromResult(new HttpResponseMessage(status)
            {
                Content = new StringContent(body, Encoding.UTF8, contentType),
            });
        }
    }
}
