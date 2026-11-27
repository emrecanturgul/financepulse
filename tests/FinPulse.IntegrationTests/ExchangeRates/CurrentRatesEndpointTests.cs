using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FinPulse.Application.Abstractions.ExchangeRates;
using FinPulse.Domain.ValueObjects;
using FinPulse.IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using static FinPulse.IntegrationTests.Infrastructure.AuthApi;

namespace FinPulse.IntegrationTests.ExchangeRates;

public sealed class CurrentRatesEndpointTests(ApiFactory factory) : IAsyncLifetime
{
    private readonly HttpClient _client = factory.CreateApiClient();

    private DateOnly Today => DateOnly.FromDateTime(factory.Clock.GetUtcNow().UtcDateTime);

    public async ValueTask InitializeAsync() => await RatesDb.ClearAsync(factory);

    public async ValueTask DisposeAsync() => await RatesDb.ClearAsync(factory);

    private async Task<JsonElement[]> GetCurrentOkAsync()
    {
        var session = await RegisterAsync(_client);
        using var response = await _client.SendAsync(Request(HttpMethod.Get, "/api/exchange-rates/current", accessToken: session.AccessToken));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement[]>())!;
    }

    [Fact]
    public async Task Anonymous_request_returns_401()
    {
        using var response = await _client.GetAsync("/api/exchange-rates/current");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Empty_rates_table_returns_an_empty_list()
    {
        var rates = await GetCurrentOkAsync();

        Assert.Empty(rates);
    }

    [Fact]
    public async Task Returns_the_latest_rate_on_or_before_today_for_each_currency()
    {
        await RatesDb.AddAsync(factory,
            RatesDb.Rate(CurrencyCode.USD, Today.AddDays(-3), 41.00m),
            RatesDb.Rate(CurrencyCode.USD, Today.AddDays(-1), 42.50m),
            // A future-dated row must never be shown as the current rate.
            RatesDb.Rate(CurrencyCode.USD, Today.AddDays(2), 99.00m),
            RatesDb.Rate(CurrencyCode.EUR, Today.AddDays(-10), 48.25m));

        var rates = await GetCurrentOkAsync();

        Assert.Collection(rates,
            usd =>
            {
                Assert.Equal("USD", usd.GetProperty("currency").GetString());
                Assert.Equal(Today.AddDays(-1).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture), usd.GetProperty("date").GetString());
                Assert.Equal(42.50m, usd.GetProperty("buyingRate").GetDecimal());
                Assert.Equal(42.60m, usd.GetProperty("sellingRate").GetDecimal());
                Assert.Equal(RatesDb.TestSource, usd.GetProperty("source").GetString());
            },
            eur =>
            {
                Assert.Equal("EUR", eur.GetProperty("currency").GetString());
                Assert.Equal(48.25m, eur.GetProperty("buyingRate").GetDecimal());
            });
    }

    [Fact]
    public async Task A_currency_without_data_is_left_out()
    {
        await RatesDb.AddAsync(factory, RatesDb.Rate(CurrencyCode.EUR, Today.AddDays(-1), 48.00m));

        var rates = await GetCurrentOkAsync();

        var only = Assert.Single(rates);
        Assert.Equal("EUR", only.GetProperty("currency").GetString());
    }

    [Fact]
    public async Task Viewer_can_read_current_rates()
    {
        var manager = await RegisterAsync(_client);
        var viewer = await CreateMemberAsync(_client, manager, "Viewer");

        using var response = await _client.SendAsync(Request(HttpMethod.Get, "/api/exchange-rates/current", accessToken: viewer.AccessToken));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public void Testing_host_runs_without_redis()
    {
        var cache = factory.Services.GetRequiredService<ICurrentRateCache>();

        Assert.Equal("NoCurrentRateCache", cache.GetType().Name);
    }

    [Fact]
    public void Testing_host_does_not_run_the_refresh_service()
    {
        var hosted = factory.Services.GetServices<IHostedService>().Select(s => s.GetType().Name);

        Assert.DoesNotContain("ExchangeRateRefreshService", hosted);
    }

    [Fact]
    public async Task Import_endpoint_does_not_exist_outside_development()
    {
        // Lead decision: any registrant is a Manager, so outside development nobody may spend the shared EVDS quota.
        var manager = await RegisterAsync(_client);

        using var response = await _client.SendAsync(Request(HttpMethod.Post, "/api/exchange-rates/import",
            new { from = "2026-01-01", to = "2026-01-31" }, manager.AccessToken));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
