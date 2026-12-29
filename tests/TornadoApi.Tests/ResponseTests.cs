using System.Net;
using Xunit;

namespace TornadoApi.Tests;

public class ResponseTests
{
    [Fact]
    public async Task CompletedJobIsFullyRead()
    {
        using var h = Harness.Create();
        h.Handler.Respond(HttpStatusCode.OK, """
            {
              "id": "550e8400-e29b-41d4-a716-446655440000",
              "url": "https://youtube.com/watch?v=dQw4w9WgXcQ",
              "status": "Completed",
              "s3_url": "https://cdn.example.com/videos/video.mp4?X-Amz-Algorithm=x",
              "subtitle_url": null,
              "error": null,
              "step": "Finished",
              "title": "Rick Astley - Never Gonna Give You Up",
              "release_date": "2009-10-25T00:00:00Z",
              "folder": "music-videos",
              "download_speed_mbps": 45.2,
              "total_duration_ms": 8050,
              "file_size": 52428800,
              "native_video_codec": "avc1",
              "download_strategy": "primary",
              "cascade_total_attempts": 1,
              "requested_quality": "best",
              "actual_quality": "1080p",
              "webhook_status": "delivered",
              "created_at": 1705507200000,
              "finished_at": 1705507260000,
              "format": "mp4",
              "audio_only": false,
              "max_duration": 7200,
              "clip_files": [
                {"clip_start": "0", "clip_end": "30", "s3_key": "videos/a_1.mp4", "s3_url": "https://x/1", "file_size": 100},
                {"clip_start": "60", "clip_end": "90", "s3_key": "videos/a_2.mp4", "s3_url": "https://x/2", "file_size": 200}
              ],
              "content_notice": {
                "code": "beginning_unavailable",
                "message": "The file contains the end of this live replay only.",
                "estimated_start_seconds": 33037.998,
                "first_served_segment": 16519,
                "delivered_seconds": 9862.002,
                "source_duration_seconds": 42900
              },
              "webhook_attempts": 1
            }
            """);

        var job = await h.Client.GetJobAsync("550e8400-e29b-41d4-a716-446655440000");

        Assert.Equal(JobStatus.Completed, job.Status);
        Assert.True(job.IsTerminal);
        Assert.Equal("https://cdn.example.com/videos/video.mp4?X-Amz-Algorithm=x", job.S3Url);
        Assert.Null(job.SubtitleUrl);
        Assert.Equal("Finished", job.Step);
        Assert.Equal(45.2, job.DownloadSpeedMbps);
        Assert.Equal(8050L, job.TotalDurationMs);
        Assert.Equal(52_428_800L, job.FileSize);
        Assert.Equal("1080p", job.ActualQuality);
        Assert.Equal(new DateTimeOffset(2024, 1, 17, 16, 0, 0, TimeSpan.Zero), job.CreatedAt);
        Assert.Equal(TimeSpan.FromMinutes(1), job.FinishedAt - job.CreatedAt);
        Assert.Equal("mp4", job.Format);
        Assert.False(job.AudioOnly);
        Assert.Equal(7200L, job.MaxDuration);
        Assert.Equal(2, job.ClipFiles!.Count);
        Assert.Equal("videos/a_2.mp4", job.ClipFiles[1].S3Key);
        Assert.Equal(200L, job.ClipFiles[1].FileSize);
        Assert.Equal("beginning_unavailable", job.ContentNotice!.Code);
        Assert.Equal(33037.998, job.ContentNotice.EstimatedStartSeconds);
        Assert.Equal(16519L, job.ContentNotice.FirstServedSegment);
        Assert.Equal(9862.002, job.ContentNotice.DeliveredSeconds);
        Assert.Equal(42900L, job.ContentNotice.SourceDurationSeconds);
        Assert.Equal(1, job.AdditionalProperties!["webhook_attempts"].GetInt32());
    }

    [Fact]
    public async Task ReencodingNoticeIsReadOnEveryCreationResponse()
    {
        const string Body = """{"job_id":"j1","reencoding_notice":"Re-encoding requires a paid plan."}""";
        using var h = Harness.Create();
        h.Handler
            .Respond(HttpStatusCode.Created, Body)
            .Respond(HttpStatusCode.Created, Body)
            .Respond(HttpStatusCode.Created, Body);

        Assert.Equal("Re-encoding requires a paid plan.", (await h.Client.CreateJobAsync("https://youtu.be/x")).ReencodingNotice);
        Assert.Equal("Re-encoding requires a paid plan.",
            (await h.Client.CreateBulkJobsAsync(new CreateBulkJobsRequest(new[] { "https://youtu.be/x" }))).ReencodingNotice);
        Assert.Equal("Re-encoding requires a paid plan.", (await h.Client.RetryJobAsync("j0")).ReencodingNotice);
    }

    [Fact]
    public async Task WarningJobExposesTheTypedFailure()
    {
        using var h = Harness.Create();
        h.Handler.Respond(HttpStatusCode.OK, """
            {
              "id": "j1",
              "url": "https://youtube.com/watch?v=x",
              "status": "Warning",
              "error": "This video is geo-restricted.",
              "error_type": "warning",
              "failure_kind": "geo_blocked",
              "failure": {
                "kind": "geo_blocked",
                "message": "This video is geo-restricted.",
                "allowed_countries": ["US", "CA"],
                "detected_by": "precheck"
              },
              "step": "Warning"
            }
            """);

        var job = await h.Client.GetJobAsync("j1");

        Assert.Equal(JobStatus.Warning, job.Status);
        Assert.Equal("warning", job.ErrorType);
        Assert.Equal("geo_blocked", job.FailureKind);
        Assert.Equal("precheck", job.Failure!.DetectedBy);
        Assert.Equal(new[] { "US", "CA" }, job.Failure.AllowedCountries);
        Assert.Null(job.Failure.BlockedCountries);
    }

    [Fact]
    public async Task UnknownStatusIsKeptAsText()
    {
        using var h = Harness.Create();
        h.Handler.Respond(HttpStatusCode.OK, """{"id":"j1","status":"SomethingNew"}""");

        var job = await h.Client.GetJobAsync("j1");

        Assert.Equal(JobStatus.Unknown, job.Status);
        Assert.Equal("SomethingNew", job.RawStatus);
        Assert.False(job.IsTerminal);
    }

    [Theory]
    [InlineData("Pending", JobStatus.Pending, false)]
    [InlineData("Processing", JobStatus.Processing, false)]
    [InlineData("Completed", JobStatus.Completed, true)]
    [InlineData("Failed", JobStatus.Failed, true)]
    [InlineData("Warning", JobStatus.Warning, true)]
    [InlineData("Skipped", JobStatus.Skipped, true)]
    [InlineData("Cancelled", JobStatus.Cancelled, true)]
    [InlineData("CancelledByAdmin", JobStatus.CancelledByAdmin, true)]
    public void EveryDocumentedStatusIsParsed(string text, JobStatus expected, bool terminal)
    {
        Assert.Equal(expected, JobStatusExtensions.ParseJobStatus(text));
        Assert.Equal(terminal, expected.IsTerminal());
    }

    [Fact]
    public async Task ListJobsIsRead()
    {
        using var h = Harness.Create();
        h.Handler.Respond(HttpStatusCode.OK, """
            {
              "jobs": [
                {"id": "a", "url": "u1", "status": "Completed", "s3_key": "videos/my-video.mp4", "error": null, "error_type": null, "step": "Finished", "created_at": 1705507200000, "finished_at": 1705507260000, "file_size": 52428800},
                {"id": "b", "url": "u2", "status": "Processing", "s3_key": null, "step": "Downloading", "created_at": 1705507100000, "finished_at": null, "file_size": null}
              ],
              "total": 142,
              "limit": 20,
              "offset": 0
            }
            """);

        var page = await h.Client.ListJobsAsync();

        Assert.Equal(142, page.Total);
        Assert.Equal(20, page.Limit);
        Assert.Equal(2, page.Jobs.Count);
        Assert.Equal("videos/my-video.mp4", page.Jobs[0].S3Key);
        Assert.Equal(JobStatus.Processing, page.Jobs[1].Status);
        Assert.Null(page.Jobs[1].FileSize);
    }

    [Fact]
    public async Task SpotifyShowCreatesABatch()
    {
        using var h = Harness.Create();
        h.Handler.Respond(HttpStatusCode.Created, """
            {
              "batch_id": "550e8400-e29b-41d4-a716-446655440001",
              "total_episodes": 2,
              "paused": true,
              "episodes": [
                {"job_id": "uuid-1", "url": "https://open.spotify.com/episode/abc", "title": "Episode 1"},
                {"job_id": "uuid-2", "url": "https://open.spotify.com/episode/def", "title": "Episode 2", "release_date": "2024-01-22"}
              ],
              "episode_jobs": ["uuid-1", "uuid-2"]
            }
            """);

        var response = await h.Client.CreateJobAsync(new CreateJobRequest("https://open.spotify.com/show/x") { Paused = true });

        Assert.True(response.IsBatch);
        Assert.Null(response.JobId);
        Assert.Equal(2, response.TotalEpisodes);
        Assert.True(response.Paused);
        Assert.Equal("Episode 2", response.Episodes![1].Title);
        Assert.Equal("2024-01-22", response.Episodes[1].ReleaseDate);
        Assert.Equal(new[] { "uuid-1", "uuid-2" }, response.JobIds);
    }

    [Fact]
    public async Task YouTubeChannelCreatesABatch()
    {
        using var h = Harness.Create();
        h.Handler.Respond(HttpStatusCode.Created, """
            {
              "batch_id": "b3",
              "total_videos": 3,
              "video_jobs": ["job-uuid-1", "job-uuid-2", "job-uuid-3"],
              "channel_id": "UCHnyfMqiRRG1u-2MsSQLbXA",
              "playlist_id": "UUHnyfMqiRRG1u-2MsSQLbXA"
            }
            """);

        var response = await h.Client.CreateJobAsync("https://www.youtube.com/@veritasium");

        Assert.True(response.IsBatch);
        Assert.Equal(3, response.TotalVideos);
        Assert.Equal("UCHnyfMqiRRG1u-2MsSQLbXA", response.ChannelId);
        Assert.Equal("UUHnyfMqiRRG1u-2MsSQLbXA", response.PlaylistId);
        Assert.Equal(3, response.JobIds.Count);
    }

    [Theory]
    [InlineData("paused", BatchStatus.Paused, 0, 0, 0, false)]
    [InlineData("processing", BatchStatus.Processing, 45, 2, 0, false)]
    [InlineData("processing", BatchStatus.Processing, 140, 1, 1, true)]
    [InlineData("completed", BatchStatus.Completed, 142, 0, 0, true)]
    [InlineData("finished", BatchStatus.Finished, 140, 2, 0, true)]
    public async Task BatchStatusAndCompletionFollowTheDocumentedRule(
        string status, BatchStatus expected, int completed, int failed, int skipped, bool finished)
    {
        using var h = Harness.Create();
        h.Handler.Respond(HttpStatusCode.OK, $$"""
            {"id":"b1","show_url":"https://open.spotify.com/show/x","status":"{{status}}","folder":null,
             "total_episodes":142,"completed_episodes":{{completed}},"failed_episodes":{{failed}},"skipped_episodes":{{skipped}},
             "episode_jobs":["uuid-1"]}
            """);

        var batch = await h.Client.GetBatchAsync("b1");

        Assert.Equal(expected, batch.Status);
        Assert.Equal(finished, batch.IsFinished);
        Assert.Equal(completed + failed + skipped, batch.DoneEpisodes);
    }

    [Fact]
    public async Task UsageOptionalFieldsAreRead()
    {
        using var h = Harness.Create();
        h.Handler.Respond(HttpStatusCode.OK, """
            {
              "client_name": "Limited Key",
              "usage_count": 100,
              "storage_usage_gb": 5.0,
              "storage_reserved_gb": 0.0,
              "storage_effective_usage_gb": 5.0,
              "billing_period_start": 1704067200,
              "billing_period_end": 1706745600,
              "current_period_usage_gb": 12,
              "storage_limit_gb": 1000.0,
              "storage_limit_bytes": 1000000000000,
              "storage_remaining_gb": 997.0,
              "max_resolution_limit": "1080",
              "max_duration_limit_seconds": 600,
              "max_filesize_limit_bytes": 524288000,
              "max_filesize_limit_mb": 500.0
            }
            """);

        var usage = await h.Client.GetUsageAsync();

        Assert.Equal("Limited Key", usage.ClientName);
        Assert.Equal(100, usage.UsageCount);
        Assert.Equal(12.0, usage.CurrentPeriodUsageGb);
        Assert.Equal(1_000_000_000_000L, usage.StorageLimitBytes);
        Assert.Equal("1080", usage.MaxResolutionLimit);
        Assert.Equal(600L, usage.MaxDurationLimitSeconds);
        Assert.Equal(500.0, usage.MaxFilesizeLimitMb);
        Assert.Null(usage.BillingError);
    }

    [Fact]
    public async Task MarketplaceUsageNoteIsRead()
    {
        using var h = Harness.Create();
        h.Handler.Respond(HttpStatusCode.OK,
            """{"client_name":"marketplace_user","usage_count":0,"storage_usage_gb":0.0,"note":"Detailed usage stats are not available for marketplace users"}""");

        var usage = await h.Client.GetUsageAsync();

        Assert.Equal("Detailed usage stats are not available for marketplace users", usage.Note);
        Assert.Null(usage.StorageReservedGb);
    }

    [Fact]
    public async Task UnreadableSuccessBodyThrowsTornadoException()
    {
        using var h = Harness.Create();
        h.Handler.Respond(HttpStatusCode.OK, "<html>not json</html>");

        var error = await Assert.ThrowsAsync<TornadoException>(() => h.Client.GetUsageAsync());

        Assert.Contains("HTTP 200", error.Message);
        Assert.IsType<System.Text.Json.JsonException>(error.InnerException);
    }
}
