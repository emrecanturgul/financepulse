using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using FinPulse.IntegrationTests.Infrastructure;
using static FinPulse.IntegrationTests.Infrastructure.AuthApi;

namespace FinPulse.IntegrationTests.Transactions;

// Real (inflation-adjusted) vs nominal reports. CPI: Aug 100, Sep 110, Oct 125, so October is the base month and
// November (no CPI yet) is carried forward with factor 1.
public sealed class RealReportTests(ApiFactory factory) : IAsyncLifetime
{
    private const string Range = "from=2026-08-01&to=2026-11-30";

    private readonly HttpClient _client = factory.CreateApiClient();

    public async ValueTask InitializeAsync()
    {
        await CpiDb.ClearAsync(factory);
        await CpiDb.AddAsync(factory, (2026, 8, 100m), (2026, 9, 110m), (2026, 10, 125m));
    }

    public async ValueTask DisposeAsync() => await CpiDb.ClearAsync(factory);

    private async Task<Guid> CategoryAsync(string token, string name, string type)
    {
        using var response = await _client.SendAsync(Request(HttpMethod.Post, "/api/categories", new { name, type }, token));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private async Task AddAsync(string token, Guid categoryId, string date, decimal amount)
    {
        using var response = await _client.SendAsync(Request(HttpMethod.Post, "/api/transactions",
            new { categoryId, date, amount, currency = "TRY" }, token));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    private async Task<string> SeedAsync()
    {
        var manager = await RegisterAsync(_client);
        var rent = await CategoryAsync(manager.AccessToken, "Kira", "Expense");
        var payroll = await CategoryAsync(manager.AccessToken, "Maaş", "Expense");
        var sales = await CategoryAsync(manager.AccessToken, "Satış", "Income");

        await AddAsync(manager.AccessToken, rent, "2026-08-10", 1000m);
        await AddAsync(manager.AccessToken, payroll, "2026-09-05", 10m);
        await AddAsync(manager.AccessToken, payroll, "2026-09-12", 10m);
        await AddAsync(manager.AccessToken, payroll, "2026-09-26", 10m);
        await AddAsync(manager.AccessToken, sales, "2026-09-20", 2000m);
        await AddAsync(manager.AccessToken, rent, "2026-11-05", 500m);
        return manager.AccessToken;
    }

    private async Task<(HttpStatusCode Status, string Body)> GetAsync(string token, string url)
    {
        using var response = await _client.SendAsync(Request(HttpMethod.Get, url, accessToken: token));
        return (response.StatusCode, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Real_summary_scales_each_month_to_base_month_prices_and_marks_carried_months()
    {
        var token = await SeedAsync();

        var (status, body) = await GetAsync(token, $"/api/reports/summary?{Range}&groupBy=month&valuation=real");
        var json = JsonDocument.Parse(body).RootElement;

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("real", json.GetProperty("valuation").GetString());
        Assert.Equal("2026-10", json.GetProperty("cpiBaseMonth").GetString());
        Assert.Equal(["2026-11"], json.GetProperty("monthsWithoutCpi").EnumerateArray().Select(x => x.GetString()));

        var buckets = json.GetProperty("buckets").EnumerateArray().ToList();
        Assert.Equal(4, buckets.Count);
        // August: 1000 * 125/100. September: 30 * 125/110 = 34.0909 (rounded once) and 2000 * 125/110 = 2272.7272.
        Assert.Equal((0m, 1250.00m), (buckets[0].GetProperty("income").GetDecimal(), buckets[0].GetProperty("expense").GetDecimal()));
        Assert.Equal((2272.73m, 34.09m), (buckets[1].GetProperty("income").GetDecimal(), buckets[1].GetProperty("expense").GetDecimal()));
        Assert.Equal((0m, 0m), (buckets[2].GetProperty("income").GetDecimal(), buckets[2].GetProperty("expense").GetDecimal()));
        // November has no CPI yet: factor 1, so the nominal 500 stays 500.
        Assert.Equal(500m, buckets[3].GetProperty("expense").GetDecimal());
        Assert.Equal(2238.64m, buckets[1].GetProperty("net").GetDecimal());

        var totals = json.GetProperty("totals");
        Assert.Equal(2272.73m, totals.GetProperty("income").GetDecimal());
        Assert.Equal(1784.09m, totals.GetProperty("expense").GetDecimal());
        Assert.Equal(488.64m, totals.GetProperty("net").GetDecimal());
    }

    [Fact]
    public async Task Real_summary_also_works_with_daily_grouping()
    {
        var token = await SeedAsync();

        var (_, body) = await GetAsync(token, "/api/reports/summary?from=2026-08-10&to=2026-08-10&groupBy=day&valuation=real");
        var json = JsonDocument.Parse(body).RootElement;

        Assert.Equal(1250.00m, json.GetProperty("buckets")[0].GetProperty("expense").GetDecimal());
        // 2026-08..2026-08 has its own value, so nothing is flagged.
        Assert.Empty(json.GetProperty("monthsWithoutCpi").EnumerateArray());
    }

    [Fact]
    public async Task Real_categories_use_one_rounding_per_category_after_summing_the_months()
    {
        var token = await SeedAsync();

        var (status, body) = await GetAsync(token, $"/api/reports/categories?{Range}&valuation=real");
        var json = JsonDocument.Parse(body).RootElement;

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("real", json.GetProperty("valuation").GetString());
        Assert.Equal("2026-10", json.GetProperty("cpiBaseMonth").GetString());
        Assert.Equal(["2026-11"], json.GetProperty("monthsWithoutCpi").EnumerateArray().Select(x => x.GetString()));

        var items = json.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal("Kira", items[0].GetProperty("categoryName").GetString());
        // 1000 * 1.25 (August) + 500 (November, carried).
        Assert.Equal(1750.00m, items[0].GetProperty("amount").GetDecimal());
        Assert.Equal(2, items[0].GetProperty("transactionCount").GetInt32());
        Assert.Equal("Maaş", items[1].GetProperty("categoryName").GetString());
        Assert.Equal(34.09m, items[1].GetProperty("amount").GetDecimal());
        Assert.Equal(3, items[1].GetProperty("transactionCount").GetInt32());
        Assert.Equal(1784.09m, json.GetProperty("total").GetDecimal());
    }

    [Fact]
    public async Task Real_mode_without_any_cpi_returns_409_with_a_turkish_message_and_nominal_still_works()
    {
        var token = await SeedAsync();
        await CpiDb.ClearAsync(factory);

        foreach (var url in new[] { $"/api/reports/summary?{Range}&valuation=real", $"/api/reports/categories?{Range}&valuation=real" })
        {
            var (status, body) = await GetAsync(token, url);
            Assert.Equal(HttpStatusCode.Conflict, status);
            Assert.Contains("TÜFE", body);
        }

        Assert.Equal(HttpStatusCode.OK, (await GetAsync(token, $"/api/reports/summary?{Range}")).Status);
        Assert.Equal(HttpStatusCode.OK, (await GetAsync(token, $"/api/reports/categories?{Range}&valuation=nominal")).Status);
    }

    [Theory]
    [InlineData("/api/reports/summary?valuation=reel")]
    [InlineData("/api/reports/categories?valuation=1")]
    public async Task Unknown_valuation_is_a_400(string url)
    {
        var token = await SeedAsync();

        var (status, _) = await GetAsync(token, url);

        Assert.Equal(HttpStatusCode.BadRequest, status);
    }

    [Fact]
    public async Task Valuation_text_is_case_insensitive()
    {
        var token = await SeedAsync();

        var (status, body) = await GetAsync(token, $"/api/reports/categories?{Range}&valuation=REAL");

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("real", JsonDocument.Parse(body).RootElement.GetProperty("valuation").GetString());
    }

    [Fact]
    public async Task Nominal_output_is_unchanged_apart_from_the_three_added_fields_and_ignores_cpi()
    {
        var token = await SeedAsync();

        var (_, defaultBody) = await GetAsync(token, $"/api/reports/summary?{Range}&groupBy=month");
        var (_, explicitBody) = await GetAsync(token, $"/api/reports/summary?{Range}&groupBy=month&valuation=nominal");
        var (_, categoriesBody) = await GetAsync(token, $"/api/reports/categories?{Range}");

        // Default and explicit nominal are the same bytes; the new fields are neutral.
        Assert.Equal(defaultBody, explicitBody);
        Assert.EndsWith(""","valuation":"nominal","cpiBaseMonth":null,"monthsWithoutCpi":[]}""", defaultBody);
        Assert.EndsWith(""","valuation":"nominal","cpiBaseMonth":null,"monthsWithoutCpi":[]}""", categoriesBody);

        // Everything before the added fields is exactly the former contract (raw numbers, untouched by CPI).
        Assert.Equal(
            """{"from":"2026-08-01","to":"2026-11-30","groupBy":"month","totals":{"income":2000.00,"expense":1530.00,"net":470.00},"buckets":[""" +
            """{"start":"2026-08-01","end":"2026-08-31","income":0,"expense":1000.00,"net":-1000.00},""" +
            """{"start":"2026-09-01","end":"2026-09-30","income":2000.00,"expense":30.00,"net":1970.00},""" +
            """{"start":"2026-10-01","end":"2026-10-31","income":0,"expense":0,"net":0},""" +
            """{"start":"2026-11-01","end":"2026-11-30","income":0,"expense":500.00,"net":-500.00}]""",
            defaultBody[..defaultBody.IndexOf(""","valuation":""", StringComparison.Ordinal)]);

        Assert.StartsWith(
            """{"from":"2026-08-01","to":"2026-11-30","type":"Expense","total":1530.00,"items":[""" +
            """{"categoryId":""",
            categoriesBody);

        // Removing the three added properties from the JSON tree leaves only the former fields.
        var node = JsonNode.Parse(defaultBody)!.AsObject();
        node.Remove("valuation");
        node.Remove("cpiBaseMonth");
        node.Remove("monthsWithoutCpi");
        Assert.Equal(["from", "to", "groupBy", "totals", "buckets"], node.Select(p => p.Key));
    }
}
