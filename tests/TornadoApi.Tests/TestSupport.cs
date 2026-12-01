using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using TornadoApi.Internal;

namespace TornadoApi.Tests;

/// <summary>A request as seen by the stub handler.</summary>
internal sealed record RecordedRequest(
    HttpMethod Method,
    Uri Uri,
    IReadOnlyDictionary<string, string> Headers,
    string? ContentType,
    string? Body)
{
    public string? Header(string name) => Headers.TryGetValue(name, out var value) ? value : null;

    public JsonElement Json() => JsonDocument.Parse(Body ?? throw new InvalidOperationException("No body")).RootElement.Clone();
}

/// <summary>In-process HTTP server stand-in: answers queued responses and records every request.</summary>
internal sealed class StubHandler : HttpMessageHandler
{
    private readonly Queue<Func<RecordedRequest, CancellationToken, Task<HttpResponseMessage>>> _responders = new();

    public List<RecordedRequest> Requests { get; } = new();

    public StubHandler Respond(HttpStatusCode status, string? body = null, Action<HttpResponseMessage>? configure = null)
    {
        _responders.Enqueue((_, _) =>
        {
            var response = new HttpResponseMessage(status);
            if (body is not null)
            {
                response.Content = new StringContent(body, Encoding.UTF8, "application/json");
            }

            configure?.Invoke(response);
            return Task.FromResult(response);
        });
        return this;
    }

    public StubHandler Respond(Func<RecordedRequest, CancellationToken, Task<HttpResponseMessage>> responder)
    {
        _responders.Enqueue(responder);
        return this;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var header in request.Headers)
        {
            headers[header.Key] = string.Join(", ", header.Value);
        }

        string? body = null;
        string? contentType = null;
        if (request.Content is not null)
        {
            body = await request.Content.ReadAsStringAsync(cancellationToken);
            contentType = request.Content.Headers.ContentType?.ToString();
        }

        var recorded = new RecordedRequest(request.Method, request.RequestUri!, headers, contentType, body);
        Requests.Add(recorded);
        if (_responders.Count == 0)
        {
            throw new InvalidOperationException($"No response queued for {request.Method} {request.RequestUri}");
        }

        return await _responders.Dequeue()(recorded, cancellationToken);
    }
}

/// <summary>Virtual clock: delays are recorded and advance time instantly, so no test sleeps.</summary>
internal sealed class FakeTime : SdkTime
{
    private static readonly DateTimeOffset Origin = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
    private long _ticks;

    public List<TimeSpan> Delays { get; } = new();

    public double Jitter { get; set; }

    public override DateTimeOffset UtcNow => Origin + TimeSpan.FromTicks(_ticks);

    public override long GetTimestamp() => _ticks;

    public override TimeSpan GetElapsedTime(long startingTimestamp) => TimeSpan.FromTicks(_ticks - startingTimestamp);

    public override Task Delay(TimeSpan delay, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Delays.Add(delay);
        _ticks += delay.Ticks;
        return Task.CompletedTask;
    }

    public override double NextJitter() => Jitter;

    public void Advance(TimeSpan by) => _ticks += by.Ticks;
}

internal sealed class Harness : IDisposable
{
    /// <summary>A fake key used only by these tests.</summary>
    public const string ApiKey = "sk_test_fake_0123456789abcdef";

    private Harness(TornadoClient client, StubHandler handler, FakeTime time)
    {
        Client = client;
        Handler = handler;
        Time = time;
    }

    public TornadoClient Client { get; }

    public StubHandler Handler { get; }

    public FakeTime Time { get; }

    public static Harness Create(Action<TornadoClientOptions>? configure = null)
    {
        var handler = new StubHandler();
        var options = new TornadoClientOptions
        {
            ApiKey = ApiKey,
            BaseAddress = new Uri("https://api.example.test/"),
        };
        configure?.Invoke(options);
        var time = new FakeTime();
        var client = new TornadoClient(options, new HttpClient(handler), time);
        return new Harness(client, handler, time);
    }

    public void Dispose() => Client.Dispose();
}

internal static class Ports
{
    public static int GetFreeTcpPort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}
