using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;

namespace FinPulse.IntegrationTests.Infrastructure;

// A real SignalR client over the test host's WebSocket, so the token travels in the query string like in a browser.
public sealed class HubListener : IAsyncDisposable
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(20);

    private readonly HubConnection _connection;
    private readonly ConcurrentQueue<(string Method, JsonElement Payload)> _received = new();

    public HubListener(ApiFactory factory, string? accessToken)
    {
        _connection = new HubConnectionBuilder()
            .WithUrl(new Uri("https://localhost/hubs/finance"), options =>
            {
                options.Transports = HttpTransportType.WebSockets;
                options.SkipNegotiation = false;
                options.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();
                // A browser cannot set headers on the upgrade, so it puts the token in the query string. The .NET client
                // would use a header, which TestServer's socket client drops; do what the browser does instead.
                options.WebSocketFactory = async (context, cancellationToken) =>
                {
                    var uri = new UriBuilder(context.Uri);
                    if (accessToken is not null)
                        uri.Query = $"{uri.Query.TrimStart('?')}&access_token={Uri.EscapeDataString(accessToken)}".TrimStart('&');
                    return await factory.Server.CreateWebSocketClient().ConnectAsync(uri.Uri, cancellationToken);
                };
                if (accessToken is not null)
                    options.AccessTokenProvider = () => Task.FromResult<string?>(accessToken);
            })
            .AddJsonProtocol(options => options.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter()))
            .Build();

        foreach (var method in new[] { "ratesUpdated", "budgetThresholdCrossed" })
            _connection.On<JsonElement>(method, payload => _received.Enqueue((method, payload)));
    }

    public HubConnectionState State => _connection.State;

    public IReadOnlyList<string> ReceivedMethods => _received.Select(r => r.Method).ToList();

    public Task StartAsync() => _connection.StartAsync();

    // Takes the next message, which must have that name; fails the test on timeout.
    public async Task<JsonElement> NextAsync(string method)
    {
        using var cts = new CancellationTokenSource(Timeout);
        while (true)
        {
            // Strictly in arrival order: an unexpected message name fails the test instead of being skipped.
            if (_received.TryPeek(out var head))
            {
                _received.TryDequeue(out _);
                Assert.Equal(method, head.Method);
                return head.Payload;
            }

            await Task.Delay(20, cts.Token);
        }
    }

    public ValueTask DisposeAsync() => _connection.DisposeAsync();
}
