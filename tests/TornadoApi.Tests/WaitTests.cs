using System.Net;
using Xunit;

namespace TornadoApi.Tests;

public class WaitTests
{
    private static string JobJson(string status, string step) =>
        $$"""{"id":"j1","url":"https://youtu.be/x","status":"{{status}}","step":"{{step}}"}""";

    [Fact]
    public async Task WaitForJobPollsUntilAFinalStatus()
    {
        using var h = Harness.Create();
        h.Handler
            .Respond(HttpStatusCode.OK, JobJson("Pending", "Queued"))
            .Respond(HttpStatusCode.OK, JobJson("Processing", "Downloading"))
            .Respond(HttpStatusCode.OK, """{"id":"j1","status":"Completed","step":"Finished","s3_url":"https://files.tornadoapi.io/videos/a.mp4?verify=x"}""");

        var job = await h.Client.WaitForJobAsync("j1", new WaitOptions { PollInterval = TimeSpan.FromSeconds(2) });

        Assert.Equal(JobStatus.Completed, job.Status);
        Assert.Equal("https://files.tornadoapi.io/videos/a.mp4?verify=x", job.S3Url);
        Assert.Equal(3, h.Handler.Requests.Count);
        Assert.Equal(new[] { TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(2) }, h.Time.Delays);
    }

    [Fact]
    public async Task WaitForJobUsesThreeSecondsByDefault()
    {
        using var h = Harness.Create();
        h.Handler
            .Respond(HttpStatusCode.OK, JobJson("Processing", "Muxing"))
            .Respond(HttpStatusCode.OK, JobJson("Failed", "Failed"));

        await h.Client.WaitForJobAsync("j1");

        Assert.Equal(new[] { TimeSpan.FromSeconds(3) }, h.Time.Delays);
    }

    [Theory]
    [InlineData("Failed")]
    [InlineData("Warning")]
    [InlineData("Skipped")]
    [InlineData("Cancelled")]
    [InlineData("CancelledByAdmin")]
    public async Task UnsuccessfulFinalStatusesAreReturnedNotThrown(string status)
    {
        using var h = Harness.Create();
        h.Handler.Respond(HttpStatusCode.OK, JobJson(status, status));

        var job = await h.Client.WaitForJobAsync("j1");

        Assert.Equal(status, job.RawStatus);
        Assert.True(job.IsTerminal);
        Assert.Empty(h.Time.Delays);
    }

    [Fact]
    public async Task WaitForJobStopsAtItsTimeout()
    {
        using var h = Harness.Create();
        for (var i = 0; i < 10; i++)
        {
            h.Handler.Respond(HttpStatusCode.OK, JobJson("Processing", "Uploading"));
        }

        var error = await Assert.ThrowsAsync<TornadoWaitTimeoutException>(() => h.Client.WaitForJobAsync("j1",
            new WaitOptions { PollInterval = TimeSpan.FromSeconds(4), Timeout = TimeSpan.FromSeconds(10) }));

        Assert.Equal("j1", error.ResourceId);
        Assert.Equal("Processing", error.LastStatus);
        Assert.Equal(TimeSpan.FromSeconds(10), error.Elapsed);
        // Polls at 0 s, 4 s, 8 s and a last one at 10 s (the wait is shortened to the deadline).
        Assert.Equal(4, h.Handler.Requests.Count);
        Assert.Equal(new[] { 4.0, 4.0, 2.0 }, h.Time.Delays.Select(d => d.TotalSeconds));
    }

    [Fact]
    public async Task WaitForJobCanBeCancelled()
    {
        using var h = Harness.Create();
        using var cts = new CancellationTokenSource();
        h.Handler.Respond((_, _) =>
        {
            cts.Cancel();
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(JobJson("Processing", "Downloading")),
            });
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => h.Client.WaitForJobAsync("j1", cancellationToken: cts.Token));
    }

    [Fact]
    public async Task InvalidWaitOptionsAreRefused()
    {
        using var h = Harness.Create();
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => h.Client.WaitForJobAsync("j1", new WaitOptions { PollInterval = TimeSpan.Zero }));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => h.Client.WaitForJobAsync("j1", new WaitOptions { Timeout = TimeSpan.FromSeconds(-5) }));
        Assert.Empty(h.Handler.Requests);
    }

    [Fact]
    public async Task WaitForBatchPollsUntilFinished()
    {
        using var h = Harness.Create();
        h.Handler
            .Respond(HttpStatusCode.OK, """{"id":"b1","status":"processing","total_episodes":3,"completed_episodes":1,"failed_episodes":0,"skipped_episodes":0,"episode_jobs":[]}""")
            .Respond(HttpStatusCode.OK, """{"id":"b1","status":"finished","total_episodes":3,"completed_episodes":2,"failed_episodes":0,"skipped_episodes":1,"episode_jobs":[]}""");

        var batch = await h.Client.WaitForBatchAsync("b1");

        Assert.Equal(BatchStatus.Finished, batch.Status);
        Assert.Equal(1, batch.SkippedEpisodes);
        Assert.Equal(new[] { TimeSpan.FromSeconds(10) }, h.Time.Delays);
    }

    [Theory]
    [InlineData("job")]
    [InlineData("batch")]
    public async Task RetriesOfAStatusRequestDoNotOutlastTheWaitTimeout(string kind)
    {
        using var h = Harness.Create();
        h.Handler.Respond(HttpStatusCode.OK, UnfinishedJson(kind));
        for (var i = 0; i < 4; i++)
        {
            h.Handler.Respond(HttpStatusCode.ServiceUnavailable, """{"error":"Service is draining","retry_after":30}""");
        }

        var error = await Assert.ThrowsAsync<TornadoWaitTimeoutException>(() => WaitAsync(h.Client, kind,
            new WaitOptions { PollInterval = TimeSpan.FromSeconds(5), Timeout = TimeSpan.FromSeconds(40) }));

        Assert.Equal("id1", error.ResourceId);
        Assert.Equal("processing", error.LastStatus, ignoreCase: true);
        Assert.IsType<TornadoServerException>(error.InnerException);
        Assert.True(h.Time.GetElapsedTime(0) <= TimeSpan.FromSeconds(40), $"waited {h.Time.GetElapsedTime(0)}");
        Assert.Equal(3, h.Handler.Requests.Count);
    }

    [Theory]
    [InlineData("job")]
    [InlineData("batch")]
    public async Task AStatusRequestThatNeverAnswersDoesNotOutlastTheWaitTimeout(string kind)
    {
        var handler = new StubHandler();
        handler.Respond(HttpStatusCode.OK, UnfinishedJson(kind)).Respond(NeverAnswerAsync);
        using var http = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
        using var client = new TornadoClient(
            new TornadoClientOptions { ApiKey = Harness.ApiKey, RequestTimeout = Timeout.InfiniteTimeSpan }, http);

        var wait = WaitAsync(client, kind,
            new WaitOptions { PollInterval = TimeSpan.FromMilliseconds(100), Timeout = TimeSpan.FromSeconds(1) });
        var error = await Assert.ThrowsAsync<TornadoWaitTimeoutException>(() => wait.WaitAsync(TimeSpan.FromSeconds(2)));

        Assert.Equal("processing", error.LastStatus, ignoreCase: true);
        Assert.IsType<TornadoRequestTimeoutException>(error.InnerException);
    }

    [Fact]
    public async Task TheReadMadeAtTheLimitHasTimeToFinish()
    {
        using var h = Harness.Create();
        h.Handler
            .Respond(HttpStatusCode.OK, UnfinishedJson("job"))
            .Respond(async (_, ct) =>
            {
                await Task.Delay(TimeSpan.FromMilliseconds(100), ct);
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(JobJson("Completed", "Finished")) };
            });

        var job = await h.Client.WaitForJobAsync("id1", new WaitOptions { Timeout = TimeSpan.FromSeconds(1) });

        Assert.Equal(JobStatus.Completed, job.Status);
    }

    [Fact]
    public async Task AFailureBeforeTheLimitIsThrownAsIs()
    {
        using var h = Harness.Create(o => o.MaxRetries = 1);
        h.Handler.Respond(HttpStatusCode.InternalServerError).Respond(HttpStatusCode.InternalServerError);

        await Assert.ThrowsAsync<TornadoServerException>(() => h.Client.WaitForJobAsync("id1"));
    }

    [Fact]
    public async Task AVeryLongLimitIsAccepted()
    {
        using var h = Harness.Create(o => o.RequestTimeout = Timeout.InfiniteTimeSpan);
        h.Handler.Respond(HttpStatusCode.OK, JobJson("Completed", "Finished"));

        var job = await h.Client.WaitForJobAsync("id1", new WaitOptions { Timeout = TimeSpan.MaxValue });

        Assert.True(job.IsTerminal);
    }

    private static string UnfinishedJson(string kind) => kind == "job"
        ? JobJson("Processing", "Downloading")
        : """{"id":"id1","status":"processing","total_episodes":3,"completed_episodes":1,"failed_episodes":0,"skipped_episodes":0,"episode_jobs":[]}""";

    private static Task WaitAsync(TornadoClient client, string kind, WaitOptions options) => kind == "job"
        ? client.WaitForJobAsync("id1", options)
        : client.WaitForBatchAsync("id1", options);

    private static async Task<HttpResponseMessage> NeverAnswerAsync(RecordedRequest request, CancellationToken cancellationToken)
    {
        await Task.Delay(Timeout.Infinite, cancellationToken);
        throw new InvalidOperationException("unreachable");
    }
}
