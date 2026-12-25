using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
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
        Assert.Equal("tornado-sdk-dotnet/" + TornadoClient.SdkVersion, seen.UserAgent);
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
    [InlineData("bulk")]
    [InlineData("retry")]
    public async Task ConnectionClosedWithoutAnAnswerDoesNotSendJobCreationTwice(string call)
    {
        using var server = new RawServer("");
        using var client = NewClient(o => o.BaseAddress = server.BaseAddress);

        await Assert.ThrowsAsync<TornadoConnectionException>(() => CreateAsync(client, call));

        Assert.Equal(1, server.Requests);
    }

    [Theory]
    [InlineData("create", true)]
    [InlineData("bulk", true)]
    [InlineData("retry", true)]
    [InlineData("create", false)]
    public async Task AConfirmedCreationIsNeverSentAgain(string call, bool connectionIsCut)
    {
        using var server = new RawServer(
            ["HTTP/1.1 201 Created\r\nContent-Type: application/json\r\nContent-Length: 500\r\n\r\n{\"job_id\":\"5"], connectionIsCut);
        using var client = NewClient(o =>
        {
            o.BaseAddress = server.BaseAddress;
            o.RequestTimeout = connectionIsCut ? TimeSpan.FromSeconds(30) : TimeSpan.FromSeconds(1);
            o.InitialRetryDelay = TimeSpan.FromMilliseconds(1);
            o.RetryJobCreationOnServerError = true;
        });

        var error = await Assert.ThrowsAnyAsync<TornadoException>(() => CreateAsync(client, call));

        Assert.Equal(1, server.Requests);
        Assert.IsType(connectionIsCut ? typeof(TornadoConnectionException) : typeof(TornadoRequestTimeoutException), error);
        Assert.Contains("was created", error.Message);
        Assert.Contains("ID", error.Message);
    }

    [Fact]
    public async Task AJobCancelledByALostAttemptIsReportedAsCancelled()
    {
        using var server = new RawServer(
            "", Answer(400, "{\"error\":\"Job cannot be cancelled (already finished)\"}"),
            Answer(200, "{\"id\":\"j1\",\"url\":\"u\",\"status\":\"Cancelled\"}"));
        using var client = NewClient(o =>
        {
            o.BaseAddress = server.BaseAddress;
            o.InitialRetryDelay = TimeSpan.FromMilliseconds(1);
        });

        var result = await client.CancelJobAsync("j1");

        Assert.Equal("cancelled", result.Status);
        Assert.Equal(3, server.Requests);
    }

    [Fact]
    public async Task AFileDeletedByALostAttemptIsReportedAsALostAnswer()
    {
        using var server = new RawServer("", Answer(400, "{\"error\":\"Job has no file to delete\"}"));
        using var client = NewClient(o =>
        {
            o.BaseAddress = server.BaseAddress;
            o.InitialRetryDelay = TimeSpan.FromMilliseconds(1);
        });

        await Assert.ThrowsAsync<TornadoConnectionException>(() => client.DeleteJobFileAsync("j1"));

        Assert.Equal(2, server.Requests);
    }

    [Theory]
    [InlineData("create")]
    [InlineData("bulk")]
    [InlineData("retry")]
    [InlineData("cancel")]
    public async Task TheResilienceHandlerOfTheReadmeDoesNotRepeatTheRequest(string call)
    {
        using var server = new RawServer("");
        // The example of the README, without what does not matter here.
        var services = new ServiceCollection();
        services.AddHttpClient("tornado")
            .AddStandardResilienceHandler(options => options.Retry.DisableForUnsafeHttpMethods());
        using var provider = services.BuildServiceProvider();
        using var client = new TornadoClient(
            new TornadoClientOptions { ApiKey = Harness.ApiKey, BaseAddress = server.BaseAddress, MaxRetries = 0 },
            provider.GetRequiredService<IHttpClientFactory>().CreateClient("tornado"));

        await Assert.ThrowsAsync<TornadoConnectionException>(() => CreateAsync(client, call));

        Assert.Equal(1, server.Requests);
    }

    private static string Answer(int status, string json) =>
        $"HTTP/1.1 {status} Status\r\nContent-Type: application/json\r\nContent-Length: {json.Length}\r\nConnection: close\r\n\r\n{json}";

    private static Task CreateAsync(TornadoClient client, string call) => call switch
    {
        "create" => client.CreateJobAsync("https://youtu.be/x"),
        "bulk" => client.CreateBulkJobsAsync(new CreateBulkJobsRequest(new[] { "https://youtu.be/x" })),
        "cancel" => client.CancelJobAsync("j1"),
        _ => client.RetryJobAsync("j1"),
    };

    /// <summary>
    /// Reads one request per connection, sends the next raw answer (possibly incomplete; the last one repeats), then
    /// closes or stalls.
    /// </summary>
    private sealed class RawServer : IDisposable
    {
        private readonly TcpListener _tcp = new(IPAddress.Loopback, 0);
        private readonly CancellationTokenSource _stop = new();
        private int _requests;

        public RawServer(params string[] answers)
            : this(answers, closeAfterAnswer: true)
        {
        }

        public RawServer(string[] answers, bool closeAfterAnswer)
        {
            _tcp.Start();
            BaseAddress = new Uri($"http://127.0.0.1:{((IPEndPoint)_tcp.LocalEndpoint).Port}/");
            _ = Task.Run(async () =>
            {
                while (true)
                {
                    _ = ServeAsync(await _tcp.AcceptTcpClientAsync(_stop.Token), answers, closeAfterAnswer);
                }
            });
        }

        public Uri BaseAddress { get; }

        public int Requests => Volatile.Read(ref _requests);

        public void Dispose()
        {
            _stop.Cancel();
            _tcp.Stop();
        }

        private async Task ServeAsync(TcpClient connection, string[] answers, bool closeAfterAnswer)
        {
            using (connection)
            {
                var stream = connection.GetStream();
                var buffer = new byte[4096];
                var text = "";
                while (!IsComplete(text))
                {
                    var read = await stream.ReadAsync(buffer, _stop.Token);
                    if (read == 0)
                    {
                        return;
                    }

                    text += Encoding.ASCII.GetString(buffer, 0, read);
                }

                var answer = answers[Math.Min(Interlocked.Increment(ref _requests), answers.Length) - 1];
                await stream.WriteAsync(Encoding.ASCII.GetBytes(answer), _stop.Token);
                if (!closeAfterAnswer)
                {
                    await Task.Delay(Timeout.Infinite, _stop.Token);
                }
            }
        }

        private static bool IsComplete(string request)
        {
            var headersEnd = request.IndexOf("\r\n\r\n", StringComparison.Ordinal);
            var length = Regex.Match(request, @"Content-Length: (\d+)");
            return headersEnd >= 0
                && request.Length >= headersEnd + 4 + (length.Success ? int.Parse(length.Groups[1].Value) : 0);
        }
    }
}
