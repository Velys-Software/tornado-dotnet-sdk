using System.Net;
using System.Text;
using Xunit;

namespace TornadoApi.Tests;

/// <summary>
/// End-to-end tests over real sockets against a local <see cref="HttpListener"/>, using the HttpClient the SDK
/// creates itself. No request leaves the machine.
/// </summary>
public sealed class LocalServerTests : IDisposable
{
    private readonly HttpListener _listener = new();
    private readonly Uri _baseAddress;

    public LocalServerTests()
    {
        var port = Ports.GetFreeTcpPort();
        _baseAddress = new Uri($"http://127.0.0.1:{port}/");
        _listener.Prefixes.Add(_baseAddress.ToString());
        _listener.Start();
    }

    public void Dispose() => _listener.Close();

    private sealed record Seen(string Method, string Path, string? UserAgent, string? ApiKey, string? ContentType, string Body);

    private async Task<Seen> ServeOnceAsync(int status, string body, Action<HttpListenerResponse>? configure = null)
    {
        var context = await _listener.GetContextAsync();
        using var reader = new StreamReader(context.Request.InputStream, Encoding.UTF8);
        var requestBody = await reader.ReadToEndAsync();
        var seen = new Seen(
            context.Request.HttpMethod,
            context.Request.Url!.PathAndQuery,
            context.Request.UserAgent,
            context.Request.Headers["x-api-key"],
            context.Request.ContentType,
            requestBody);

        context.Response.StatusCode = status;
        context.Response.ContentType = "application/json";
        configure?.Invoke(context.Response);
        var bytes = Encoding.UTF8.GetBytes(body);
        context.Response.ContentLength64 = bytes.Length;
        await context.Response.OutputStream.WriteAsync(bytes);
        context.Response.Close();
        return seen;
    }

    private TornadoClient NewClient(Action<TornadoClientOptions>? configure = null)
    {
        var options = new TornadoClientOptions { ApiKey = Harness.ApiKey, BaseAddress = _baseAddress };
        configure?.Invoke(options);
        return new TornadoClient(options);
    }

    [Fact]
    public async Task CreateJobOverTheWire()
    {
        using var client = NewClient();
        var server = ServeOnceAsync(201, """{"job_id":"550e8400-e29b-41d4-a716-446655440000"}""");

        var response = await client.CreateJobAsync(new CreateJobRequest("https://www.youtube.com/watch?v=dQw4w9WgXcQ")
        {
            Format = "mp4",
            Filename = "my-video",
        });
        var seen = await server;

        Assert.Equal("550e8400-e29b-41d4-a716-446655440000", response.JobId);
        Assert.Equal("POST", seen.Method);
        Assert.Equal("/jobs", seen.Path);
        Assert.Equal("tornado-sdk-dotnet/0.1.0", seen.UserAgent);
        Assert.Equal(Harness.ApiKey, seen.ApiKey);
        Assert.Equal("application/json", seen.ContentType);
        Assert.Equal("""{"url":"https://www.youtube.com/watch?v=dQw4w9WgXcQ","format":"mp4","filename":"my-video"}""", seen.Body);
    }

    [Fact]
    public async Task RetryAfterOverTheWire()
    {
        using var client = NewClient(o => o.InitialRetryDelay = TimeSpan.FromMilliseconds(10));
        var server = Task.Run(async () =>
        {
            await ServeOnceAsync(503, """{"error":"rate_limiter_unavailable"}""", r => r.AddHeader("Retry-After", "1"));
            return await ServeOnceAsync(200, """{"client_name":"x","usage_count":7,"storage_usage_gb":1.5}""");
        });

        var started = DateTime.UtcNow;
        var usage = await client.GetUsageAsync();
        var elapsed = DateTime.UtcNow - started;
        await server;

        Assert.Equal(7, usage.UsageCount);
        Assert.True(elapsed >= TimeSpan.FromSeconds(0.9), $"waited only {elapsed}");
    }

    [Fact]
    public async Task RedirectsAreNotFollowedSoTheKeyStaysOnTheApiHost()
    {
        using var client = NewClient();
        var server = ServeOnceAsync(302, "", r => r.RedirectLocation = "http://elsewhere.invalid/steal");

        var error = await Assert.ThrowsAsync<TornadoApiException>(() => client.GetUsageAsync());
        await server;

        Assert.Equal(302, error.StatusCode);
    }

    [Theory]
    [InlineData("create")]
    [InlineData("retry")]
    public async Task ConnectionClosedWithoutAnAnswerDoesNotSendJobCreationTwice(string call)
    {
        using var listener = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var requests = 0;
        var server = Task.Run(async () =>
        {
            while (true)
            {
                using var connection = await listener.AcceptTcpClientAsync();
                var stream = connection.GetStream();
                var buffer = new byte[4096];
                var text = "";
                while (!text.Contains("\r\n\r\n") || (call == "create" && !text.EndsWith('}')))
                {
                    var read = await stream.ReadAsync(buffer);
                    if (read == 0)
                    {
                        break;
                    }

                    text += Encoding.ASCII.GetString(buffer, 0, read);
                }

                Interlocked.Increment(ref requests);
            }
        });
        using var client = NewClient(o => o.BaseAddress = new Uri($"http://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}/"));

        await Assert.ThrowsAsync<TornadoConnectionException>(async () =>
        {
            if (call == "create")
            {
                await client.CreateJobAsync("https://youtu.be/x");
            }
            else
            {
                await client.RetryJobAsync("j1");
            }
        });
        listener.Stop();

        Assert.Equal(1, Volatile.Read(ref requests));
    }
}
