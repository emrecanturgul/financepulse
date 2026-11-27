using System.Net;
using FinPulse.IntegrationTests.Infrastructure;
using static FinPulse.IntegrationTests.Infrastructure.AuthApi;

namespace FinPulse.IntegrationTests.ExchangeRates;

// Rates are readable by every signed-in user, so their inputs are the only limit on what one request may ask for.
public sealed class RateQueryValidationTests(ApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateApiClient();

    private async Task<HttpStatusCode> GetStatusAsync(string url)
    {
        var session = await RegisterAsync(_client);
        using var response = await _client.SendAsync(Request(HttpMethod.Get, url, accessToken: session.AccessToken));
        return response.StatusCode;
    }

    [Fact]
    public async Task History_range_over_ten_years_returns_400()
    {
        Assert.Equal(HttpStatusCode.BadRequest, await GetStatusAsync("/api/exchange-rates?currency=USD&from=2000-01-01&to=2026-01-01"));
    }

    [Fact]
    public async Task History_with_end_before_start_returns_400()
    {
        Assert.Equal(HttpStatusCode.BadRequest, await GetStatusAsync("/api/exchange-rates?currency=USD&from=2026-02-01&to=2026-01-01"));
    }

    [Theory]
    [InlineData("TRY")]
    [InlineData("99")]
    [InlineData("GBP")]
    public async Task Unsupported_currency_returns_400(string currency)
    {
        Assert.Equal(HttpStatusCode.BadRequest, await GetStatusAsync($"/api/exchange-rates/on-or-before?currency={currency}&date=2026-01-05"));
    }

    [Fact]
    public async Task Malformed_date_returns_400()
    {
        Assert.Equal(HttpStatusCode.BadRequest, await GetStatusAsync("/api/exchange-rates/on-or-before?currency=USD&date=2026-13-45"));
    }

    [Fact]
    public async Task History_requires_a_token()
    {
        using var response = await _client.GetAsync("/api/exchange-rates?currency=USD&from=2026-01-01&to=2026-01-31");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
