using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using FinPulse.Application.Common;
using FinPulse.Domain.ValueObjects;
using FinPulse.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static FinPulse.IntegrationTests.Infrastructure.AuthApi;

namespace FinPulse.IntegrationTests.Realtime;

public sealed class RealtimeHubTests(ApiFactory factory) : IAsyncLifetime
{
    private const string Month = "2018-03";
    private const string Day = "2018-03-10";

    private readonly HttpClient _client = factory.CreateApiClient();
    private readonly List<HubListener> _listeners = [];

    public ValueTask InitializeAsync()
    {
        factory.Notifier.Reset();
        return ValueTask.CompletedTask;
    }

    public async ValueTask DisposeAsync()
    {
        factory.Notifier.Reset();
        foreach (var listener in _listeners)
            await listener.DisposeAsync();
    }

    private async Task<HubListener> ConnectAsync(string token)
    {
        var listener = new HubListener(factory, token);
        _listeners.Add(listener);
        await listener.StartAsync();
        return listener;
    }

    private Task<HttpResponseMessage> Send(HttpMethod method, string url, string token, object? body = null) =>
        _client.SendAsync(Request(method, url, body, token));

    private async Task<Guid> CategoryAsync(string token, string name, string type = "Expense")
    {
        using var response = await Send(HttpMethod.Post, "/api/categories", token, new { name, type });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private async Task BudgetAsync(string token, Guid categoryId, decimal amount)
    {
        using var response = await Send(HttpMethod.Put, "/api/budgets", token, new { categoryId, month = Month, amount });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private async Task<HttpResponseMessage> SpendAsync(string token, Guid categoryId, decimal amount) =>
        await Send(HttpMethod.Post, "/api/transactions", token, new { categoryId, date = Day, amount, currency = "TRY" });

    private async Task SpendOkAsync(string token, Guid categoryId, decimal amount)
    {
        using var response = await SpendAsync(token, categoryId, amount);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    // Every connection gets this one, so awaiting it proves earlier company-only messages were not meant for you.
    private Task BarrierAsync() => factory.Notifier.RatesUpdatedAsync([], 0, CancellationToken.None);

    // ---- Connection and authentication ----

    [Fact]
    public async Task Connecting_without_a_token_is_rejected()
    {
        var listener = new HubListener(factory, accessToken: null);
        _listeners.Add(listener);

        var error = await Assert.ThrowsAsync<HttpRequestException>(listener.StartAsync);

        Assert.Equal(HttpStatusCode.Unauthorized, error.StatusCode);
    }

    [Fact]
    public async Task Connecting_with_a_garbage_token_is_rejected()
    {
        var listener = new HubListener(factory, accessToken: "not-a-jwt");
        _listeners.Add(listener);

        var error = await Assert.ThrowsAsync<HttpRequestException>(listener.StartAsync);

        Assert.Equal(HttpStatusCode.Unauthorized, error.StatusCode);
    }

    [Fact]
    public async Task Connecting_with_a_valid_token_succeeds()
    {
        var manager = await RegisterAsync(_client);

        var listener = await ConnectAsync(manager.AccessToken);

        Assert.Equal(HubConnectionState.Connected, listener.State);
    }

    [Fact]
    public async Task Query_string_token_is_not_accepted_outside_hub_paths()
    {
        var manager = await RegisterAsync(_client);

        using var viaQuery = await _client.GetAsync($"/api/auth/me?access_token={manager.AccessToken}");
        using var viaHeader = await GetMeAsync(_client, manager.AccessToken);

        Assert.Equal(HttpStatusCode.Unauthorized, viaQuery.StatusCode);
        Assert.Equal(HttpStatusCode.OK, viaHeader.StatusCode);
    }

    // ---- Logging ----

    [Fact]
    public async Task Hub_token_never_reaches_the_logs_and_the_latency_is_logged()
    {
        var manager = await RegisterAsync(_client);
        var listener = await ConnectAsync(manager.AccessToken);

        await BarrierAsync();
        await listener.NextAsync("ratesUpdated");
        await listener.DisposeAsync();

        var logs = ReadAllLogs();

        Assert.Contains("/hubs/finance", logs);                       // the hub requests were logged ...
        Assert.DoesNotContain(manager.AccessToken, logs);             // ... without their query string
        Assert.DoesNotContain("access_token", logs);
        Assert.Contains("ratesUpdated handed to SignalR", logs);       // task 77, server side
    }

    private string ReadAllLogs()
    {
        var text = new StringBuilder();
        foreach (var file in Directory.GetFiles(factory.LogDirectory))
        {
            using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(stream);
            text.Append(reader.ReadToEnd());
        }

        return text.ToString();
    }

    // ---- budgetThresholdCrossed ----

    [Fact]
    public async Task Company_receives_80_then_100_and_another_company_receives_nothing()
    {
        var a = await RegisterAsync(_client);
        var b = await RegisterAsync(_client);
        var listenerA = await ConnectAsync(a.AccessToken);
        var listenerB = await ConnectAsync(b.AccessToken);

        var rent = await CategoryAsync(a.AccessToken, "Kira");
        await BudgetAsync(a.AccessToken, rent, 1000m);

        await SpendOkAsync(a.AccessToken, rent, 790m);   // 79 %: nothing
        await SpendOkAsync(a.AccessToken, rent, 10m);    // 79 -> 80 %: crosses 80

        var eighty = await listenerA.NextAsync("budgetThresholdCrossed");
        Assert.Equal(80, eighty.GetProperty("threshold").GetInt32());
        Assert.Equal("Kira", eighty.GetProperty("categoryName").GetString());
        Assert.Equal(Month, eighty.GetProperty("month").GetString());
        Assert.Equal(rent, eighty.GetProperty("categoryId").GetGuid());
        Assert.Equal(1000m, eighty.GetProperty("budget").GetDecimal());
        Assert.Equal(800m, eighty.GetProperty("spent").GetDecimal());
        Assert.Equal(0.8m, eighty.GetProperty("usage").GetDecimal());
        Assert.Matches(@"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}\.\d{3}Z$", eighty.GetProperty("publishedAt").GetString());

        await SpendOkAsync(a.AccessToken, rent, 50m);    // 80 -> 85 %: no new threshold
        await SpendOkAsync(a.AccessToken, rent, 160m);   // 85 -> 101 %: crosses 100
        var hundred = await listenerA.NextAsync("budgetThresholdCrossed");
        Assert.Equal(100, hundred.GetProperty("threshold").GetInt32());
        Assert.Equal(1.01m, hundred.GetProperty("usage").GetDecimal());

        // Company B hears only the barrier; its first message being ratesUpdated proves nothing of A's reached it.
        await BarrierAsync();
        await listenerB.NextAsync("ratesUpdated");
        await listenerA.NextAsync("ratesUpdated");
        Assert.Empty(listenerB.ReceivedMethods);
        Assert.Equal(2, factory.Notifier.BudgetCalls.Count);
    }

    [Fact]
    public async Task Jumping_from_below_80_to_over_100_sends_only_100()
    {
        var manager = await RegisterAsync(_client);
        var listener = await ConnectAsync(manager.AccessToken);
        var category = await CategoryAsync(manager.AccessToken, "Enerji");
        await BudgetAsync(manager.AccessToken, category, 1000m);

        await SpendOkAsync(manager.AccessToken, category, 790m);
        await SpendOkAsync(manager.AccessToken, category, 220m);   // 79 -> 101

        var message = await listener.NextAsync("budgetThresholdCrossed");
        Assert.Equal(100, message.GetProperty("threshold").GetInt32());
        Assert.Single(factory.Notifier.BudgetCalls);
    }

    [Fact]
    public async Task Other_companys_transaction_does_not_notify_this_company()
    {
        var a = await RegisterAsync(_client);
        var b = await RegisterAsync(_client);
        var listenerA = await ConnectAsync(a.AccessToken);
        var categoryB = await CategoryAsync(b.AccessToken, "Kira");
        await BudgetAsync(b.AccessToken, categoryB, 100m);

        await SpendOkAsync(b.AccessToken, categoryB, 95m);

        await BarrierAsync();
        await listenerA.NextAsync("ratesUpdated");               // first message is the barrier, not B's threshold
        var call = Assert.Single(factory.Notifier.BudgetCalls);
        Assert.Equal(b.CompanyId, call.CompanyId);
    }

    [Fact]
    public async Task Income_category_and_category_without_budget_send_nothing()
    {
        var manager = await RegisterAsync(_client);
        var income = await CategoryAsync(manager.AccessToken, "Satış", "Income");
        var noBudget = await CategoryAsync(manager.AccessToken, "Ofis");
        var otherMonth = await CategoryAsync(manager.AccessToken, "Seyahat");
        await BudgetAsync(manager.AccessToken, otherMonth, 100m);   // budget exists for 2018-03 only

        await SpendOkAsync(manager.AccessToken, income, 5000m);
        await SpendOkAsync(manager.AccessToken, noBudget, 5000m);
        using (var response = await Send(HttpMethod.Post, "/api/transactions", manager.AccessToken,
                   new { categoryId = otherMonth, date = "2018-04-10", amount = 500m, currency = "TRY" }))
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        Assert.Empty(factory.Notifier.BudgetCalls);
    }

    [Fact]
    public async Task A_failing_notifier_does_not_fail_the_transaction()
    {
        var manager = await RegisterAsync(_client);
        var category = await CategoryAsync(manager.AccessToken, "Kira");
        await BudgetAsync(manager.AccessToken, category, 100m);
        factory.Notifier.FailWith = new InvalidOperationException("push is down");

        using var response = await SpendAsync(manager.AccessToken, category, 90m);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Single(factory.Notifier.BudgetCalls);              // it was attempted and swallowed
        var stored = await factory.WithDbAsync(db => db.Transactions.CountAsync(t => t.CategoryId == category));
        Assert.Equal(1, stored);
    }

    // ---- ratesUpdated (the refresh trigger itself is in RatesUpdatedPublishTests) ----

    [Fact]
    public async Task Rates_message_reaches_every_company_with_the_item_shape_of_the_current_endpoint()
    {
        await RatesDb.ClearAsync(factory);
        try
        {
            var a = await RegisterAsync(_client);
            var b = await RegisterAsync(_client);
            var listenerA = await ConnectAsync(a.AccessToken);
            var listenerB = await ConnectAsync(b.AccessToken);
            var today = factory.Clock.GetTurkeyToday();
            await RatesDb.AddAsync(factory, RatesDb.Rate(CurrencyCode.USD, today, 40m), RatesDb.Rate(CurrencyCode.EUR, today, 44m));

            using var current = await Send(HttpMethod.Get, "/api/exchange-rates/current", a.AccessToken);
            var expected = JsonNode.Parse(await current.Content.ReadAsStringAsync())!.AsArray();
            await using var scope = factory.Services.CreateAsyncScope();
            var rates = await scope.ServiceProvider.GetRequiredService<FinPulse.Application.Features.ExchangeRates.CurrentExchangeRates>()
                .LoadLatestAsync(CancellationToken.None);
            await factory.Notifier.RatesUpdatedAsync(rates, 0, CancellationToken.None);

            foreach (var listener in new[] { listenerA, listenerB })
            {
                var message = await listener.NextAsync("ratesUpdated");
                Assert.Matches(@"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}\.\d{3}Z$", message.GetProperty("publishedAt").GetString());
                var actual = JsonNode.Parse(message.GetProperty("rates").GetRawText())!.AsArray();
                Assert.Equal(2, actual.Count);
                for (var i = 0; i < expected.Count; i++)
                    Assert.True(JsonNode.DeepEquals(expected[i], actual[i]), $"item {i}: {actual[i]} != {expected[i]}");
            }
        }
        finally
        {
            await RatesDb.ClearAsync(factory);
        }
    }
}
