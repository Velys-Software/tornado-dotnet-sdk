using System.Net;
using System.Text.Json;
using Xunit;

namespace TornadoApi.Tests;

public class RequestTests
{
    [Fact]
    public async Task EveryRequestCarriesApiKeyUserAgentAndAcceptHeaders()
    {
        using var h = Harness.Create();
        h.Handler.Respond(HttpStatusCode.OK, """{"client_name":"x","usage_count":1,"storage_usage_gb":0.5}""");

        await h.Client.GetUsageAsync();

        var request = Assert.Single(h.Handler.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal("https://api.example.test/usage", request.Uri.ToString());
        Assert.Equal(Harness.ApiKey, request.Header("x-api-key"));
        Assert.Equal("tornado-sdk-dotnet/" + TornadoClient.SdkVersion, request.Header("User-Agent"));
        Assert.Equal("application/json", request.Header("Accept"));
        Assert.Null(request.Body);
    }

    [Fact]
    public async Task CreateJobWithOnlyUrlSendsOnlyUrl()
    {
        using var h = Harness.Create();
        h.Handler.Respond(HttpStatusCode.Created, """{"job_id":"550e8400-e29b-41d4-a716-446655440000"}""");

        var response = await h.Client.CreateJobAsync("https://www.youtube.com/watch?v=dQw4w9WgXcQ");

        var request = Assert.Single(h.Handler.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("/jobs", request.Uri.AbsolutePath);
        Assert.Equal("application/json", request.ContentType);
        Assert.Equal("""{"url":"https://www.youtube.com/watch?v=dQw4w9WgXcQ"}""", request.Body);
        Assert.Equal("550e8400-e29b-41d4-a716-446655440000", response.JobId);
        Assert.False(response.IsBatch);
        Assert.Equal(new[] { "550e8400-e29b-41d4-a716-446655440000" }, response.JobIds);
    }

    [Fact]
    public async Task CreateJobSerializesEveryDocumentedOptionInSnakeCase()
    {
        using var h = Harness.Create();
        h.Handler.Respond(HttpStatusCode.Created, """{"job_id":"j1"}""");

        await h.Client.CreateJobAsync(new CreateJobRequest("https://www.youtube.com/watch?v=abc")
        {
            Format = "mkv",
            VideoCodec = "h265",
            AudioCodec = "opus",
            AudioBitrate = "256k",
            VideoQuality = 20,
            Filename = "my-video",
            Folder = "music",
            WebhookUrl = "https://myapp.example/webhook",
            AudioOnly = false,
            DownloadSubtitles = true,
            DownloadThumbnail = true,
            QualityPreset = "high",
            MaxResolution = "720",
            Clips = new[] { new ClipRange("0", "30"), new ClipRange("01:00", "01:30") },
            LiveRecording = true,
            LiveFromStart = true,
            MaxDuration = 3600,
            WaitForVideo = true,
            EnableProgressWebhook = true,
            StorageProvider = StorageProvider.Gcs,
            Paused = true,
            Cookies = "# Netscape HTTP Cookie File",
        });

        var json = h.Handler.Requests[0].Json();
        Assert.Equal("mkv", json.GetProperty("format").GetString());
        Assert.Equal("h265", json.GetProperty("video_codec").GetString());
        Assert.Equal("opus", json.GetProperty("audio_codec").GetString());
        Assert.Equal("256k", json.GetProperty("audio_bitrate").GetString());
        Assert.Equal(20, json.GetProperty("video_quality").GetInt32());
        Assert.Equal("my-video", json.GetProperty("filename").GetString());
        Assert.Equal("music", json.GetProperty("folder").GetString());
        Assert.Equal("https://myapp.example/webhook", json.GetProperty("webhook_url").GetString());
        Assert.False(json.GetProperty("audio_only").GetBoolean());
        Assert.True(json.GetProperty("download_subtitles").GetBoolean());
        Assert.True(json.GetProperty("download_thumbnail").GetBoolean());
        Assert.Equal("high", json.GetProperty("quality_preset").GetString());
        Assert.Equal("720", json.GetProperty("max_resolution").GetString());
        var clips = json.GetProperty("clips");
        Assert.Equal(2, clips.GetArrayLength());
        Assert.Equal("01:00", clips[1].GetProperty("clip_start").GetString());
        Assert.Equal("01:30", clips[1].GetProperty("clip_end").GetString());
        Assert.True(json.GetProperty("live_recording").GetBoolean());
        Assert.True(json.GetProperty("live_from_start").GetBoolean());
        Assert.Equal(3600, json.GetProperty("max_duration").GetInt32());
        Assert.True(json.GetProperty("wait_for_video").GetBoolean());
        Assert.True(json.GetProperty("enable_progress_webhook").GetBoolean());
        Assert.Equal("gcs", json.GetProperty("storage_provider").GetString());
        Assert.True(json.GetProperty("paused").GetBoolean());
        Assert.Equal("# Netscape HTTP Cookie File", json.GetProperty("cookies").GetString());
        Assert.False(json.TryGetProperty("storage", out _));
        Assert.False(json.TryGetProperty("clip_start", out _));
    }

    [Theory]
    [InlineData("s3")]
    [InlineData("blob")]
    [InlineData("gcs")]
    [InlineData("oss")]
    public async Task InlineStorageIsSentWithItsProviderTag(string provider)
    {
        InlineStorage storage = provider switch
        {
            "s3" => new S3Storage("https://s3.us-east-1.amazonaws.com", "my-videos", "us-east-1", "AKIAEXAMPLE", "secretEXAMPLE")
            {
                FolderPrefix = "downloads/",
                BaseFolder = "videos",
            },
            "blob" => new AzureBlobStorage("account", "container") { SasToken = "sv=2024" },
            "gcs" => new GcsStorage("project", "bucket", "{\"type\":\"service_account\"}"),
            _ => new OssStorage("https://oss-cn-hangzhou.aliyuncs.com", "bucket", "id", "secret"),
        };
        using var h = Harness.Create();
        h.Handler.Respond(HttpStatusCode.Created, """{"job_id":"j1"}""");

        await h.Client.CreateJobAsync(new CreateJobRequest("https://youtu.be/abc") { Storage = storage });

        var sent = h.Handler.Requests[0].Json().GetProperty("storage");
        Assert.Equal(provider, sent.GetProperty("provider").GetString());
        Assert.Equal("provider", sent.EnumerateObject().First().Name);
        switch (provider)
        {
            case "s3":
                Assert.Equal("https://s3.us-east-1.amazonaws.com", sent.GetProperty("endpoint").GetString());
                Assert.Equal("my-videos", sent.GetProperty("bucket").GetString());
                Assert.Equal("us-east-1", sent.GetProperty("region").GetString());
                Assert.Equal("AKIAEXAMPLE", sent.GetProperty("access_key").GetString());
                Assert.Equal("secretEXAMPLE", sent.GetProperty("secret_key").GetString());
                Assert.Equal("downloads/", sent.GetProperty("folder_prefix").GetString());
                Assert.Equal("videos", sent.GetProperty("base_folder").GetString());
                break;
            case "blob":
                Assert.Equal("account", sent.GetProperty("account_name").GetString());
                Assert.Equal("container", sent.GetProperty("container").GetString());
                Assert.Equal("sv=2024", sent.GetProperty("sas_token").GetString());
                Assert.False(sent.TryGetProperty("account_key", out _));
                break;
            case "gcs":
                Assert.Equal("project", sent.GetProperty("project_id").GetString());
                Assert.Equal("{\"type\":\"service_account\"}", sent.GetProperty("service_account_json").GetString());
                break;
            default:
                Assert.Equal("id", sent.GetProperty("access_key_id").GetString());
                Assert.Equal("secret", sent.GetProperty("access_key_secret").GetString());
                break;
        }
    }

    [Fact]
    public async Task ListJobsBuildsTheDocumentedQueryString()
    {
        using var h = Harness.Create();
        h.Handler.Respond(HttpStatusCode.OK, """{"jobs":[],"total":0,"limit":50,"offset":100}""");

        await h.Client.ListJobsAsync(new ListJobsOptions { Limit = 50, Offset = 100, Status = JobStatus.CancelledByAdmin });

        Assert.Equal("/jobs?limit=50&offset=100&status=cancelled_by_admin", h.Handler.Requests[0].Uri.PathAndQuery);
    }

    [Fact]
    public async Task ListJobsWithoutOptionsSendsNoQueryString()
    {
        using var h = Harness.Create();
        h.Handler.Respond(HttpStatusCode.OK, """{"jobs":[],"total":0,"limit":20,"offset":0}""");

        await h.Client.ListJobsAsync();

        Assert.Equal("/jobs", h.Handler.Requests[0].Uri.PathAndQuery);
    }

    [Fact]
    public async Task UnknownStatusCannotBeUsedAsAFilter()
    {
        using var h = Harness.Create();
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => h.Client.ListJobsAsync(new ListJobsOptions { Status = JobStatus.Unknown }));
        Assert.Empty(h.Handler.Requests);
    }

    [Fact]
    public async Task JobAndBatchActionsUseTheDocumentedRoutes()
    {
        using var h = Harness.Create();
        h.Handler
            .Respond(HttpStatusCode.OK, """{"message":"Job cancelled successfully","job_id":"j1","status":"cancelled"}""")
            .Respond(HttpStatusCode.Created, """{"job_id":"j2","original_job_id":"j1","message":"Job re-queued successfully"}""")
            .Respond(HttpStatusCode.OK, """{"message":"File deleted successfully","job_id":"j1","deleted_key":"videos/a.mp4"}""")
            .Respond(HttpStatusCode.OK, """{"updated":1,"errors":["Job xyz does not belong to this batch"]}""")
            .Respond(HttpStatusCode.OK, """{"batch_id":"b1","started_jobs":142,"status":"processing"}""")
            .Respond(HttpStatusCode.OK, """{"show_id":"11VjrLJfoiNvgjjqov4RWh","has_video":true,"episodes_scanned":100,"total_episodes":100,"determinate":true,"cached":false}""");

        var cancel = await h.Client.CancelJobAsync("j1");
        var retry = await h.Client.RetryJobAsync("j1");
        var deleted = await h.Client.DeleteJobFileAsync("j1");
        var renamed = await h.Client.RenameBatchJobsAsync("b1", new[] { new BatchJobRename("j1", "01 - Introduction") });
        var started = await h.Client.StartBatchAsync("b1");
        var show = await h.Client.GetSpotifyShowHasVideoAsync("11VjrLJfoiNvgjjqov4RWh");

        var r = h.Handler.Requests;
        Assert.Equal((HttpMethod.Delete, "/jobs/j1"), (r[0].Method, r[0].Uri.AbsolutePath));
        Assert.Equal((HttpMethod.Post, "/jobs/j1/retry"), (r[1].Method, r[1].Uri.AbsolutePath));
        Assert.Equal("", r[1].Body);
        Assert.Equal((HttpMethod.Delete, "/jobs/j1/file"), (r[2].Method, r[2].Uri.AbsolutePath));
        Assert.Equal("", r[2].Body);
        Assert.Equal((HttpMethod.Patch, "/batch/b1/jobs"), (r[3].Method, r[3].Uri.AbsolutePath));
        Assert.Equal("""{"renames":[{"job_id":"j1","filename":"01 - Introduction"}]}""", r[3].Body);
        Assert.Equal((HttpMethod.Post, "/batch/b1/start"), (r[4].Method, r[4].Uri.AbsolutePath));
        Assert.Equal((HttpMethod.Get, "/spotify/show/11VjrLJfoiNvgjjqov4RWh/hasVideo"), (r[5].Method, r[5].Uri.AbsolutePath));

        Assert.Equal("cancelled", cancel.Status);
        Assert.Equal("j2", retry.JobId);
        Assert.Equal("j1", retry.OriginalJobId);
        Assert.Equal("videos/a.mp4", deleted.DeletedKey);
        Assert.Null(deleted.DeletedFiles);
        Assert.Equal(1, renamed.Updated);
        Assert.Single(renamed.Errors);
        Assert.Equal(142, started.StartedJobs);
        Assert.True(show.HasVideo);
        Assert.True(show.Determinate);
    }

    [Fact]
    public async Task DeleteJobFileSendsTheOriginalStorageBlock()
    {
        using var h = Harness.Create();
        h.Handler.Respond(HttpStatusCode.OK, """{"message":"Clips deleted successfully","job_id":"j1","deleted_files":2}""");

        var response = await h.Client.DeleteJobFileAsync("j1",
            new S3Storage("https://acc.r2.cloudflarestorage.com", "bucket", "auto", "id", "secret"));

        var request = h.Handler.Requests[0];
        Assert.Equal("application/json", request.ContentType);
        Assert.Equal("s3", request.Json().GetProperty("storage").GetProperty("provider").GetString());
        Assert.Equal(2, response.DeletedFiles);
    }

    [Fact]
    public async Task BulkReportsRejectedItems()
    {
        using var h = Harness.Create();
        h.Handler.Respond(HttpStatusCode.Created,
            """{"batch_id":"b1","total_jobs":1,"job_ids":["j1"],"rejected_jobs":[1]}""");
        h.Handler.Respond(HttpStatusCode.Created, """{"batch_id":"b2","total_jobs":1,"job_ids":["j2"]}""");
        var request = new CreateBulkJobsRequest(new[] { new BulkJobItem("https://youtu.be/a"), new BulkJobItem("https://youtu.be/b") });

        Assert.Equal(new[] { 1 }, (await h.Client.CreateBulkJobsAsync(request)).RejectedJobs);
        Assert.Empty((await h.Client.CreateBulkJobsAsync(request)).RejectedJobs);
    }

    [Fact]
    public async Task BulkSendsJobsAndSharedOptions()
    {
        using var h = Harness.Create();
        h.Handler.Respond(HttpStatusCode.Created,
            """{"batch_id":"b1","total_jobs":2,"job_ids":["660f9511-f30c-52e5-b827-557766551111","660f9511-f30c-52e5-b827-557766551112"]}""");

        var response = await h.Client.CreateBulkJobsAsync(new CreateBulkJobsRequest(new[]
        {
            new BulkJobItem("https://youtube.com/watch?v=video1") { Filename = "first" },
            new BulkJobItem("https://youtube.com/watch?v=video2"),
        })
        {
            Folder = "my-downloads",
            Format = "m4a",
            AudioOnly = true,
            AudioBitrate = "320k",
            WebhookUrl = "https://myapp.example/hook",
        });

        var request = h.Handler.Requests[0];
        Assert.Equal("/jobs/bulk", request.Uri.AbsolutePath);
        var json = request.Json();
        Assert.Equal(2, json.GetProperty("jobs").GetArrayLength());
        Assert.Equal("first", json.GetProperty("jobs")[0].GetProperty("filename").GetString());
        Assert.False(json.GetProperty("jobs")[1].TryGetProperty("filename", out _));
        Assert.Equal("my-downloads", json.GetProperty("folder").GetString());
        Assert.Equal("m4a", json.GetProperty("format").GetString());
        Assert.True(json.GetProperty("audio_only").GetBoolean());
        Assert.Equal("https://myapp.example/hook", json.GetProperty("webhook_url").GetString());
        Assert.Equal(2, response.TotalJobs);
        Assert.Equal(2, response.JobIds.Count);
    }

    [Fact]
    public async Task MetadataAndIsShortPostTheUrl()
    {
        using var h = Harness.Create();
        h.Handler
            .Respond(HttpStatusCode.OK, """{"title":"T","duration":213.0,"width":1920,"height":1080,"extractor":"YouTube","view_count":1500000000,"upload_date":"20091025","filesize_approx":52428800}""")
            .Respond(HttpStatusCode.OK, """{"is_short":false,"video_type":"live","width":null,"height":null,"aspect_ratio":null,"duration_seconds":0}""");

        var metadata = await h.Client.GetMetadataAsync("https://www.youtube.com/watch?v=dQw4w9WgXcQ");
        var shortInfo = await h.Client.IsShortAsync("https://www.youtube.com/live/abc");

        Assert.Equal("/metadata", h.Handler.Requests[0].Uri.AbsolutePath);
        Assert.Equal("""{"url":"https://www.youtube.com/watch?v=dQw4w9WgXcQ"}""", h.Handler.Requests[0].Body);
        Assert.Equal("/is-short", h.Handler.Requests[1].Uri.AbsolutePath);
        Assert.Equal(213.0, metadata.Duration);
        Assert.Equal(1_500_000_000L, metadata.ViewCount);
        Assert.Null(metadata.LikeCount);
        Assert.Equal("live", shortInfo.VideoType);
        Assert.Null(shortInfo.Width);
        Assert.Null(shortInfo.AspectRatio);
    }

    [Fact]
    public async Task IdentifiersAreEscapedInThePath()
    {
        using var h = Harness.Create();
        h.Handler.Respond(HttpStatusCode.OK, """{"id":"a/b?c","status":"Pending"}""");

        await h.Client.GetJobAsync("a/b?c");

        Assert.Equal("/jobs/a%2Fb%3Fc", h.Handler.Requests[0].Uri.AbsolutePath);
    }

    [Fact]
    public async Task BaseAddressWithAPathPrefixIsKept()
    {
        var handler = new StubHandler().Respond(HttpStatusCode.OK, """{"client_name":"x","usage_count":0,"storage_usage_gb":0}""");
        using var client = new TornadoClient(
            new TornadoClientOptions { ApiKey = Harness.ApiKey, BaseAddress = new Uri("http://localhost:8080/proxy") },
            new HttpClient(handler));

        await client.GetUsageAsync();

        Assert.Equal("http://localhost:8080/proxy/usage", handler.Requests[0].Uri.ToString());
    }

    [Fact]
    public async Task ArgumentsAreValidatedBeforeAnyRequest()
    {
        using var h = Harness.Create();
        await Assert.ThrowsAsync<ArgumentException>(() => h.Client.GetJobAsync(" "));
        await Assert.ThrowsAsync<ArgumentNullException>(() => h.Client.CreateJobAsync((CreateJobRequest)null!));
        await Assert.ThrowsAsync<ArgumentException>(() => h.Client.CreateJobAsync(""));
        await Assert.ThrowsAsync<ArgumentException>(() => h.Client.GetMetadataAsync(""));
        Assert.Empty(h.Handler.Requests);
    }

    [Theory]
    [InlineData(".")]
    [InlineData("..")]
    public async Task DotSegmentsAreRefusedAsIdentifiers(string id)
    {
        using var h = Harness.Create();
        await Assert.ThrowsAsync<ArgumentException>(() => h.Client.GetJobAsync(id));
        await Assert.ThrowsAsync<ArgumentException>(() => h.Client.DeleteJobFileAsync(id));
        await Assert.ThrowsAsync<ArgumentException>(() => h.Client.StartBatchAsync(id));
        Assert.Empty(h.Handler.Requests);
    }
}
