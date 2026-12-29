using System.Net;
using System.Net.Http.Headers;
using Xunit;

namespace TornadoApi.Tests;

public class RetryTests
{
    private const string UsageBody = """{"client_name":"x","usage_count":1,"storage_usage_gb":0}""";
    private const string JobCreated = """{"job_id":"j1"}""";

    [Fact]
    public async Task RateLimitHonoursRetryAfterHeader()
    {
        using var h = Harness.Create();
        h.Handler
            .Respond(HttpStatusCode.TooManyRequests,
                """{"error":"rate_limit_exceeded","message":"Too many requests","retry_after":1}""",
                r => r.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromSeconds(2)))
            .Respond(HttpStatusCode.OK, UsageBody);

        var usage = await h.Client.GetUsageAsync();

        Assert.Equal(1, usage.UsageCount);
        Assert.Equal(2, h.Handler.Requests.Count);
        Assert.Equal(new[] { TimeSpan.FromSeconds(2) }, h.Time.Delays);
    }

    [Fact]
    public async Task RetryAfterFromTheJsonBodyIsUsedWhenTheHeaderIsAbsent()
    {
        using var h = Harness.Create();
        h.Handler
            .Respond(HttpStatusCode.ServiceUnavailable, """{"error":"Service is draining, try another node","retry_after":30}""")
            .Respond(HttpStatusCode.OK, UsageBody);

        await h.Client.GetUsageAsync();

        Assert.Equal(new[] { TimeSpan.FromSeconds(30) }, h.Time.Delays);
    }

    [Fact]
    public async Task RetryAfterAsAnHttpDateIsHonoured()
    {
        using var h = Harness.Create();
        h.Handler
            .Respond(HttpStatusCode.TooManyRequests, null,
                r => r.Headers.RetryAfter = new RetryConditionHeaderValue(h.Time.UtcNow.AddSeconds(5)))
            .Respond(HttpStatusCode.OK, UsageBody);

        await h.Client.GetUsageAsync();

        Assert.Equal(new[] { TimeSpan.FromSeconds(5) }, h.Time.Delays);
    }

    [Fact]
    public async Task ServerErrorsAreRetriedWithGrowingWaits()
    {
        using var h = Harness.Create(o => o.InitialRetryDelay = TimeSpan.FromSeconds(1));
        h.Handler
            .Respond(HttpStatusCode.InternalServerError, """{"error":"internal_error"}""")
            .Respond(HttpStatusCode.BadGateway)
            .Respond(HttpStatusCode.GatewayTimeout)
            .Respond(HttpStatusCode.OK, UsageBody);

        await h.Client.GetUsageAsync();

        Assert.Equal(4, h.Handler.Requests.Count);
        Assert.Equal(new[] { TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(4) }, h.Time.Delays);
    }

    [Fact]
    public async Task JitterAddsAtMostTwentyPercentAndKeepsWaitsGrowing()
    {
        using var h = Harness.Create(o => o.InitialRetryDelay = TimeSpan.FromSeconds(1));
        h.Time.Jitter = 0.999;
        h.Handler
            .Respond(HttpStatusCode.InternalServerError)
            .Respond(HttpStatusCode.InternalServerError)
            .Respond(HttpStatusCode.OK, UsageBody);

        await h.Client.GetUsageAsync();

        Assert.InRange(h.Time.Delays[0], TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1.2));
        Assert.InRange(h.Time.Delays[1], TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(2.4));
    }

    [Fact]
    public async Task WaitsAreCappedByMaxRetryDelay()
    {
        using var h = Harness.Create(o =>
        {
            o.MaxRetries = 5;
            o.InitialRetryDelay = TimeSpan.FromSeconds(1);
            o.MaxRetryDelay = TimeSpan.FromSeconds(3);
        });
        for (var i = 0; i < 5; i++)
        {
            h.Handler.Respond(HttpStatusCode.InternalServerError);
        }

        h.Handler.Respond(HttpStatusCode.OK, UsageBody);

        await h.Client.GetUsageAsync();

        Assert.Equal(new[] { 1.0, 2.0, 3.0, 3.0, 3.0 }, h.Time.Delays.Select(d => d.TotalSeconds));
    }

    [Fact]
    public async Task ExhaustedRetriesThrowTheLastError()
    {
        using var h = Harness.Create(o => o.MaxRetries = 2);
        for (var i = 0; i < 3; i++)
        {
            h.Handler.Respond(HttpStatusCode.ServiceUnavailable, """{"error":"billing_status_unavailable"}""");
        }

        var error = await Assert.ThrowsAsync<TornadoServerException>(() => h.Client.GetUsageAsync());

        Assert.Equal(503, error.StatusCode);
        Assert.Equal("billing_status_unavailable", error.ErrorCode);
        Assert.Equal(3, h.Handler.Requests.Count);
    }

    [Fact]
    public async Task RateLimitStillFailingThrowsRateLimitException()
    {
        using var h = Harness.Create(o => o.MaxRetries = 1);
        h.Handler
            .Respond(HttpStatusCode.TooManyRequests, """{"error":"rate_limit_exceeded","retry_after":1,"limit_requests_per_second":1000}""")
            .Respond(HttpStatusCode.TooManyRequests, """{"error":"rate_limit_exceeded","retry_after":1,"limit_requests_per_second":1000}""");

        var error = await Assert.ThrowsAsync<TornadoRateLimitException>(() => h.Client.CreateJobAsync("https://youtu.be/x"));

        Assert.Equal(TimeSpan.FromSeconds(1), error.RetryAfter);
        Assert.Equal(1000, error.Details!.Value.GetProperty("limit_requests_per_second").GetInt32());
        Assert.Equal(2, h.Handler.Requests.Count);
    }

    [Fact]
    public async Task RetryAfterLongerThanMaxRetryDelayIsNotWaitedFor()
    {
        using var h = Harness.Create(o => o.MaxRetryDelay = TimeSpan.FromSeconds(10));
        h.Handler.Respond(HttpStatusCode.TooManyRequests, """{"error":"Server is at capacity, please retry later","retry_after":30}""");

        var error = await Assert.ThrowsAsync<TornadoRateLimitException>(() => h.Client.GetUsageAsync());

        Assert.Equal(TimeSpan.FromSeconds(30), error.RetryAfter);
        Assert.Single(h.Handler.Requests);
        Assert.Empty(h.Time.Delays);
    }

    [Fact]
    public async Task ClientErrorsAreNotRetried()
    {
        using var h = Harness.Create();
        h.Handler.Respond(HttpStatusCode.Forbidden, """{"error":"key_paused"}""");

        await Assert.ThrowsAsync<TornadoPermissionDeniedException>(() => h.Client.GetUsageAsync());

        Assert.Single(h.Handler.Requests);
    }

    [Fact]
    public async Task MaxRetriesZeroDisablesRetries()
    {
        using var h = Harness.Create(o => o.MaxRetries = 0);
        h.Handler.Respond(HttpStatusCode.TooManyRequests, """{"error":"rate_limit_exceeded"}""");

        await Assert.ThrowsAsync<TornadoRateLimitException>(() => h.Client.GetUsageAsync());

        Assert.Single(h.Handler.Requests);
    }

    [Fact]
    public async Task JobCreationIsRetriedOnRateLimit()
    {
        using var h = Harness.Create();
        h.Handler
            .Respond(HttpStatusCode.TooManyRequests, """{"error":"rate_limit_exceeded"}""")
            .Respond(HttpStatusCode.Created, JobCreated);

        var response = await h.Client.CreateJobAsync("https://youtu.be/x");

        Assert.Equal("j1", response.JobId);
        Assert.Equal(2, h.Handler.Requests.Count);
        Assert.Equal(h.Handler.Requests[0].Body, h.Handler.Requests[1].Body);
    }

    [Theory]
    [InlineData("create")]
    [InlineData("bulk")]
    [InlineData("retry")]
    public async Task JobCreationIsNotRetriedOnAServerErrorWithoutRetryAfter(string call)
    {
        using var h = Harness.Create();
        h.Handler.Respond(HttpStatusCode.ServiceUnavailable, """{"error":"Service temporarily unavailable"}""");

        Func<Task> act = call switch
        {
            "create" => () => h.Client.CreateJobAsync("https://youtu.be/x"),
            "bulk" => () => h.Client.CreateBulkJobsAsync(new CreateBulkJobsRequest(new[] { "https://youtu.be/x" })),
            _ => () => h.Client.RetryJobAsync("j0"),
        };

        await Assert.ThrowsAsync<TornadoServerException>(act);
        Assert.Single(h.Handler.Requests);
    }

    [Fact]
    public async Task JobCreationIsRetriedOnAServerErrorThatAsksForARetry()
    {
        using var h = Harness.Create();
        h.Handler
            .Respond(HttpStatusCode.ServiceUnavailable, """{"error":"Service is draining, try another node","retry_after":30}""",
                r => r.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromSeconds(30)))
            .Respond(HttpStatusCode.Created, JobCreated);

        await h.Client.CreateJobAsync("https://youtu.be/x");

        Assert.Equal(2, h.Handler.Requests.Count);
        Assert.Equal(new[] { TimeSpan.FromSeconds(30) }, h.Time.Delays);
    }

    [Fact]
    public async Task JobCreationServerErrorRetriesCanBeEnabled()
    {
        using var h = Harness.Create(o => o.RetryJobCreationOnServerError = true);
        h.Handler
            .Respond(HttpStatusCode.InternalServerError)
            .Respond(HttpStatusCode.Created, JobCreated);

        await h.Client.CreateJobAsync("https://youtu.be/x");

        Assert.Equal(2, h.Handler.Requests.Count);
    }

    [Fact]
    public async Task TimeoutsAreRetriedForReads()
    {
        using var h = Harness.Create(o =>
        {
            o.MaxRetries = 2;
            o.RequestTimeout = TimeSpan.FromMilliseconds(50);
        });
        for (var i = 0; i < 3; i++)
        {
            h.Handler.Respond(async (_, ct) =>
            {
                await Task.Delay(Timeout.Infinite, ct);
                return new HttpResponseMessage(HttpStatusCode.OK);
            });
        }

        await Assert.ThrowsAsync<TornadoRequestTimeoutException>(() => h.Client.GetJobAsync("j1"));

        Assert.Equal(3, h.Handler.Requests.Count);
        Assert.Equal(2, h.Time.Delays.Count);
    }

    [Fact]
    public async Task ConnectionErrorsAreRetriedForReads()
    {
        using var h = Harness.Create();
        h.Handler
            .Respond((_, _) => throw new HttpRequestException("Connection reset"))
            .Respond(HttpStatusCode.OK, """{"id":"j1","status":"Pending"}""");

        var job = await h.Client.GetJobAsync("j1");

        Assert.Equal(JobStatus.Pending, job.Status);
        Assert.Equal(2, h.Handler.Requests.Count);
    }

    [Fact]
    public async Task ConnectionErrorsAreNotRetriedForJobCreation()
    {
        using var h = Harness.Create();
        h.Handler.Respond((_, _) => throw new HttpRequestException("Connection reset"));

        await Assert.ThrowsAsync<TornadoConnectionException>(() => h.Client.CreateJobAsync("https://youtu.be/x"));

        Assert.Single(h.Handler.Requests);
    }

    [Theory]
    [InlineData(500)]
    [InlineData(502)]
    [InlineData(504)]
    [InlineData(520)]
    [InlineData(524)]
    public async Task JobCreationIsNotRetriedWhenAGatewayAsksForARetry(int status)
    {
        // Such an error can follow a job that was created: its Retry-After does not make a second POST safe.
        using var h = Harness.Create();
        h.Handler
            .Respond((HttpStatusCode)status, """{"title":"Bad gateway","retryable":true,"retry_after":60}""",
                r => r.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromSeconds(60)))
            .Respond(HttpStatusCode.Created, JobCreated);

        await Assert.ThrowsAsync<TornadoServerException>(() => h.Client.CreateJobAsync("https://youtu.be/x"));

        Assert.Single(h.Handler.Requests);
    }

    [Theory]
    [InlineData("connection")]
    [InlineData("timeout")]
    [InlineData("server error")]
    public async Task ACancellationWhoseAnswerWasLostIsReportedAsDone(string firstFailure)
    {
        using var h = Harness.Create(o => o.RequestTimeout = TimeSpan.FromMilliseconds(100));
        LoseTheAnswer(h.Handler, firstFailure);
        h.Handler
            .Respond(HttpStatusCode.BadRequest, AlreadyFinished)
            .Respond(HttpStatusCode.OK, """{"id":"j1","status":"Cancelled"}""");

        var response = await h.Client.CancelJobAsync("j1");

        Assert.Equal("j1", response.JobId);
        Assert.Equal("cancelled", response.Status);
        Assert.Equal(new[] { "DELETE", "DELETE", "GET" }, h.Handler.Requests.Select(r => r.Method.Method));
    }

    [Theory]
    [InlineData(200, """{"id":"j1","status":"Completed"}""")]
    [InlineData(404, "null")]
    public async Task ARefusedCancellationIsThrownWhenTheJobIsNotCancelled(int readStatus, string readBody)
    {
        using var h = Harness.Create();
        LoseTheAnswer(h.Handler, "connection");
        h.Handler
            .Respond(HttpStatusCode.BadRequest, AlreadyFinished)
            .Respond((HttpStatusCode)readStatus, readBody);

        var error = await Assert.ThrowsAsync<TornadoBadRequestException>(() => h.Client.CancelJobAsync("j1"));

        Assert.Equal("Job cannot be cancelled (already finished)", error.ErrorCode);
        Assert.Equal(3, h.Handler.Requests.Count);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ACancellationRefusedAtOnceIsThrownWithoutReadingTheJob(bool rateLimitedFirst)
    {
        using var h = Harness.Create();
        if (rateLimitedFirst)
        {
            h.Handler.Respond(HttpStatusCode.TooManyRequests);
        }

        h.Handler.Respond(HttpStatusCode.BadRequest, AlreadyFinished);

        await Assert.ThrowsAsync<TornadoBadRequestException>(() => h.Client.CancelJobAsync("j1"));

        Assert.All(h.Handler.Requests, r => Assert.Equal(HttpMethod.Delete, r.Method));
    }

    [Fact]
    public async Task AFileDeletionWhoseAnswerWasLostThrowsTheFirstFailure()
    {
        using var h = Harness.Create();
        LoseTheAnswer(h.Handler, "connection");
        h.Handler
            .Respond(HttpStatusCode.ServiceUnavailable)
            .Respond(HttpStatusCode.BadRequest, """{"error":"Job has no file to delete"}""");

        await Assert.ThrowsAsync<TornadoConnectionException>(() => h.Client.DeleteJobFileAsync("j1"));

        Assert.Equal(3, h.Handler.Requests.Count);
    }

    [Fact]
    public async Task AFileDeletionRefusedAtOnceIsThrown()
    {
        using var h = Harness.Create();
        h.Handler.Respond(HttpStatusCode.BadRequest, """{"error":"Job has no file to delete"}""");

        await Assert.ThrowsAsync<TornadoBadRequestException>(() => h.Client.DeleteJobFileAsync("j1"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("<html>")]
    [InlineData("null")]
    public async Task AConfirmedCreationWithAnUnreadableBodySaysThatTheJobExists(string body)
    {
        using var h = Harness.Create(o => o.RetryJobCreationOnServerError = true);
        h.Handler.Respond(HttpStatusCode.Created, body);

        var error = await Assert.ThrowsAsync<TornadoException>(() => h.Client.CreateJobAsync("https://youtu.be/x"));

        Assert.Contains("was created", error.Message);
        Assert.Contains("HTTP 201", error.Message);
        Assert.Single(h.Handler.Requests);
    }

    private const string AlreadyFinished = """{"error":"Job cannot be cancelled (already finished)"}""";

    private static void LoseTheAnswer(StubHandler handler, string failure) => _ = failure switch
    {
        "connection" => handler.Respond((_, _) => throw new HttpRequestException("Connection reset")),
        "timeout" => handler.Respond(async (_, ct) =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            return new HttpResponseMessage(HttpStatusCode.OK);
        }),
        _ => handler.Respond(HttpStatusCode.BadGateway),
    };
}
