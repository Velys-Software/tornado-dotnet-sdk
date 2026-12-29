using System.Net;
using System.Text;
using Xunit;

namespace TornadoApi.Tests;

public class ErrorTests
{
    [Fact]
    public async Task BadRequestCarriesStatusCodeAndMessage()
    {
        using var h = Harness.Create();
        h.Handler.Respond(HttpStatusCode.BadRequest, """{"error":"Invalid resolution '4k'."}""");

        var error = await Assert.ThrowsAsync<TornadoBadRequestException>(
            () => h.Client.CreateJobAsync(new CreateJobRequest("https://youtu.be/x") { MaxResolution = "4k" }));

        Assert.Equal(400, error.StatusCode);
        Assert.Equal("Invalid resolution '4k'.", error.ErrorCode);
        Assert.Null(error.ErrorMessage);
        Assert.Equal("Tornado API returned HTTP 400 for POST /jobs: Invalid resolution '4k'.", error.Message);
        Assert.Single(h.Handler.Requests);
    }

    [Fact]
    public async Task MissingCredentialsWithEmptyBodyIsAnAuthenticationError()
    {
        using var h = Harness.Create();
        h.Handler.Respond(HttpStatusCode.Unauthorized);

        var error = await Assert.ThrowsAsync<TornadoAuthenticationException>(() => h.Client.GetUsageAsync());

        Assert.Equal(401, error.StatusCode);
        Assert.Null(error.ErrorCode);
        Assert.Null(error.ResponseBody);
        Assert.Equal("Tornado API returned HTTP 401 for GET /usage", error.Message);
        Assert.Single(h.Handler.Requests);
    }

    [Fact]
    public async Task ForbiddenExposesTheStableCodeAndExtraFields()
    {
        using var h = Harness.Create();
        h.Handler.Respond(HttpStatusCode.Forbidden, """
            {"error":"budget_paused","message":"Monthly budget reached.","billing_url":"https://dash.tornadoapi.io/dashboard/billing"}
            """);

        var error = await Assert.ThrowsAsync<TornadoPermissionDeniedException>(() => h.Client.CreateJobAsync("https://youtu.be/x"));

        Assert.Equal("budget_paused", error.ErrorCode);
        Assert.Equal("Monthly budget reached.", error.ErrorMessage);
        Assert.Equal("https://dash.tornadoapi.io/dashboard/billing", error.Details!.Value.GetProperty("billing_url").GetString());
        Assert.Equal("Tornado API returned HTTP 403 for POST /jobs: budget_paused - Monthly budget reached.", error.Message);
    }

    [Fact]
    public async Task NotFoundWithNullBody()
    {
        using var h = Harness.Create();
        h.Handler.Respond(HttpStatusCode.NotFound, "null");

        var error = await Assert.ThrowsAsync<TornadoNotFoundException>(() => h.Client.GetJobAsync("missing"));

        Assert.Equal(404, error.StatusCode);
        Assert.Null(error.ErrorCode);
        Assert.Equal("Tornado API returned HTTP 404 for GET /jobs/missing", error.Message);
    }

    [Theory]
    [InlineData(HttpStatusCode.Conflict)]
    [InlineData(HttpStatusCode.RequestEntityTooLarge)]
    [InlineData(HttpStatusCode.UnsupportedMediaType)]
    [InlineData(HttpStatusCode.UnprocessableEntity)]
    public async Task PlainTextRejectionsAreReadWithoutJson(HttpStatusCode status)
    {
        using var h = Harness.Create();
        h.Handler.Respond(status, configure: response =>
            response.Content = new StringContent("Failed to deserialize the JSON body: missing field `url`", Encoding.UTF8, "text/plain"));

        var error = await Assert.ThrowsAsync<TornadoApiException>(() => h.Client.CreateJobAsync("https://youtu.be/x"));

        Assert.Equal(typeof(TornadoApiException), error.GetType());
        Assert.Equal((int)status, error.StatusCode);
        Assert.Null(error.ErrorCode);
        Assert.Null(error.Details);
        Assert.Equal("Failed to deserialize the JSON body: missing field `url`", error.ResponseBody);
        Assert.EndsWith(": Failed to deserialize the JSON body: missing field `url`", error.Message);
    }

    [Fact]
    public async Task ApiKeyNeverAppearsInExceptionsEvenIfTheServerEchoesIt()
    {
        using var h = Harness.Create(o => o.MaxRetries = 0);
        h.Handler.Respond(HttpStatusCode.Unauthorized,
            $$"""{"error":"invalid_api_key","message":"Key {{Harness.ApiKey}} is unknown"}""");

        var error = await Assert.ThrowsAsync<TornadoAuthenticationException>(() => h.Client.GetUsageAsync());

        Assert.DoesNotContain(Harness.ApiKey, error.ToString());
        Assert.DoesNotContain(Harness.ApiKey, error.ResponseBody);
        Assert.DoesNotContain(Harness.ApiKey, error.ErrorMessage);
        Assert.DoesNotContain(Harness.ApiKey, error.Details!.Value.GetRawText());
        Assert.Contains("[REDACTED]", error.ErrorMessage);
    }

    [Fact]
    public void ApiKeyNeverAppearsInObjectRepresentations()
    {
        var options = new TornadoClientOptions { ApiKey = Harness.ApiKey };
        using var client = new TornadoClient(options);

        Assert.DoesNotContain(Harness.ApiKey, options.ToString());
        Assert.DoesNotContain(Harness.ApiKey, System.Text.Json.JsonSerializer.Serialize(options));
        Assert.DoesNotContain(Harness.ApiKey, client.ToString());
        Assert.Contains("***", client.ToString());
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("sk_live_with\nnewline")]
    [InlineData("sk_live_with space")]
    public void InvalidApiKeysAreRefusedWithoutBeingEchoed(string key)
    {
        var error = Assert.Throws<ArgumentException>(() => new TornadoClient(key));

        if (key.Trim().Length > 0)
        {
            Assert.DoesNotContain(key, error.ToString());
        }
    }

    [Fact]
    public async Task ApiKeyNeverAppearsInATimeoutOrConnectionError()
    {
        using var h = Harness.Create(o =>
        {
            o.MaxRetries = 0;
            o.RequestTimeout = TimeSpan.FromMilliseconds(50);
        });
        h.Handler
            .Respond(async (_, ct) =>
            {
                await Task.Delay(Timeout.Infinite, ct);
                return new HttpResponseMessage(HttpStatusCode.OK);
            })
            .Respond((_, _) => throw new HttpRequestException("Connection refused (api.example.test:443)"));

        var timeout = await Assert.ThrowsAsync<TornadoRequestTimeoutException>(() => h.Client.GetUsageAsync());
        var connection = await Assert.ThrowsAsync<TornadoConnectionException>(() => h.Client.GetUsageAsync());

        Assert.DoesNotContain(Harness.ApiKey, timeout.ToString());
        Assert.DoesNotContain(Harness.ApiKey, connection.ToString());
        Assert.Contains("GET /usage", timeout.Message);
        Assert.Contains("Connection refused", connection.Message);
    }

    [Fact]
    public async Task CallerCancellationIsNotWrapped()
    {
        using var h = Harness.Create();
        using var cts = new CancellationTokenSource();
        h.Handler.Respond(async (_, ct) =>
        {
            cts.Cancel();
            await Task.Delay(Timeout.Infinite, ct);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => h.Client.GetUsageAsync(cts.Token));
        Assert.Single(h.Handler.Requests);
    }

    [Fact]
    public async Task DisposedClientRefusesCalls()
    {
        var h = Harness.Create();
        h.Dispose();

        await Assert.ThrowsAsync<ObjectDisposedException>(() => h.Client.GetUsageAsync());
    }

    [Fact]
    public async Task TimeoutOfAnInjectedHttpClientIsNotReportedAsRequestTimeout()
    {
        using var http = new HttpClient(new StubHandler().Respond(async (_, ct) =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            return new HttpResponseMessage(HttpStatusCode.OK);
        }))
        { Timeout = TimeSpan.FromMilliseconds(50) };
        using var client = new TornadoClient(
            new TornadoClientOptions { ApiKey = Harness.ApiKey, MaxRetries = 0, RequestTimeout = TimeSpan.FromMinutes(5) }, http);

        var error = await Assert.ThrowsAsync<TornadoRequestTimeoutException>(() => client.GetUsageAsync());

        Assert.DoesNotContain("00:05:00", error.Message);
        Assert.Contains("GET /usage", error.Message);
    }

    [Theory]
    [InlineData("utf8")]
    [InlineData("unknown-charset")]
    public async Task AnUnknownCharsetDoesNotHideTheError(string charset)
    {
        using var h = Harness.Create(o => o.MaxRetries = 0);
        h.Handler.Respond(HttpStatusCode.BadGateway, """{"error":"Bad gateway"}""",
            r => r.Content.Headers.ContentType!.CharSet = charset);

        var error = await Assert.ThrowsAsync<TornadoServerException>(() => h.Client.GetUsageAsync());

        Assert.Equal("Bad gateway", error.ErrorCode);
    }
}
