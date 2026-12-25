using System.Text;
using System.Text.Json;
using TornadoApi.Webhooks;
using Xunit;

namespace TornadoApi.Tests;

public class WebhookTests
{
    private const string SavedKey = "whk_test_fake_key_value";

    [Fact]
    public void MatchingKeyIsAccepted() =>
        Assert.True(TornadoWebhooks.VerifyKey(SavedKey, SavedKey));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("whk_test_fake_key_valuE")]
    [InlineData("whk_test_fake_key_value ")]
    [InlineData("whk_test_fake_key")]
    public void MissingOrDifferentKeyIsRejected(string? received) =>
        Assert.False(TornadoWebhooks.VerifyKey(received, SavedKey));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void EmptyExpectedKeyRejectsEverything(string? expected)
    {
        Assert.False(TornadoWebhooks.VerifyKey("", expected));
        Assert.False(TornadoWebhooks.VerifyKey("anything", expected));
    }

    [Fact]
    public void HeaderNamesAreTheDocumentedOnes()
    {
        Assert.Equal("X-Tornado-Webhook-Key", TornadoWebhooks.KeyHeaderName);
        Assert.Equal("X-Tornado-Signature", TornadoWebhooks.SignatureHeaderName);
    }

    [Fact]
    public void SignatureHeaderIsParsed()
    {
        Assert.True(TornadoWebhooks.TryParseSignatureHeader("t=1764590400,v1=5f3a9bC0", out var signature));

        Assert.Equal(1764590400, signature.Timestamp);
        Assert.Equal(new DateTimeOffset(2025, 12, 1, 12, 0, 0, TimeSpan.Zero), signature.TimestampUtc);
        Assert.Equal(new[] { "5f3a9bC0" }, signature.V1Signatures);
    }

    [Fact]
    public void SignatureHeaderToleratesSpacesSeveralV1AndUnknownSchemes()
    {
        Assert.True(TornadoWebhooks.TryParseSignatureHeader(" t=10 , v1=aa, v0=zz-ignored ,v1=BB", out var signature));

        Assert.Equal(10, signature.Timestamp);
        Assert.Equal(new[] { "aa", "BB" }, signature.V1Signatures);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("v1=abcdef")]
    [InlineData("t=1764590400")]
    [InlineData("t=abc,v1=abcdef")]
    [InlineData("t=-5,v1=abcdef")]
    [InlineData("t=1764590400,v1=")]
    [InlineData("t=1764590400,v1=xyz")]
    [InlineData("t=1,t=2,v1=ab")]
    [InlineData("t=1764590400;v1=abcdef")]
    [InlineData("t=99999999999999,v1=ab")]
    public void MalformedSignatureHeadersAreRejected(string? header) =>
        Assert.False(TornadoWebhooks.TryParseSignatureHeader(header, out _));

    [Fact]
    public void ReplayWindowIsEnforced()
    {
        Assert.True(TornadoWebhooks.TryParseSignatureHeader("t=1764590400,v1=ab", out var signature));
        var signedAt = DateTimeOffset.FromUnixTimeSeconds(1764590400);

        Assert.True(signature.IsTimestampWithin(TimeSpan.FromMinutes(5), signedAt.AddMinutes(4)));
        Assert.True(signature.IsTimestampWithin(TimeSpan.FromMinutes(5), signedAt.AddMinutes(-5)));
        Assert.False(signature.IsTimestampWithin(TimeSpan.FromMinutes(5), signedAt.AddMinutes(6)));
        Assert.False(signature.IsTimestampWithin(TimeSpan.FromMinutes(5), signedAt.AddMinutes(-6)));
        Assert.Throws<ArgumentOutOfRangeException>(() => signature.IsTimestampWithin(TimeSpan.FromSeconds(-1), signedAt));
    }

    [Fact]
    public void CompletedEventIsRead()
    {
        var evt = TornadoWebhooks.ParseJobEvent("""
            {
              "type": "job_completed",
              "job_id": "550e8400-e29b-41d4-a716-446655440000",
              "status": "completed",
              "url": "https://youtube.com/watch?v=x",
              "key": "videos/my-video.mp4",
              "s3_url": "https://my-bucket.s3.amazonaws.com/videos/my-video.mp4?X-Amz-Signature=x",
              "folder": "my-folder",
              "title": "My Video Title",
              "release_date": "2026-01-19T06:00:00Z",
              "channel": "My Channel",
              "reencoding_notice": "Re-encoding requires a paid plan.",
              "content_notice": {"code":"beginning_unavailable","message":"m","estimated_start_seconds":1764.0,"first_served_segment":1764},
              "subtitle_key": "videos/my-video.en.vtt",
              "subtitle_url": null,
              "clip_files": [{"clip_start":"0","clip_end":"10","s3_key":"k","s3_url":"u","file_size":5}]
            }
            """);

        Assert.Equal(JobWebhookEventTypes.JobCompleted, evt.Type);
        Assert.Equal("videos/my-video.mp4", evt.Key);
        Assert.Equal("my-folder", evt.Folder);
        Assert.Null(evt.SubtitleUrl);
        Assert.Equal("My Channel", evt.Channel);
        Assert.Equal("Re-encoding requires a paid plan.", evt.ReencodingNotice);
        Assert.Equal(1764.0, evt.ContentNotice!.EstimatedStartSeconds);
        Assert.Null(evt.ContentNotice.DeliveredSeconds);
        Assert.Null(evt.AdditionalProperties);
        Assert.Equal(5L, evt.ClipFiles![0].FileSize);
    }

    [Fact]
    public void WarningSkippedBatchAndProgressEventsAreRead()
    {
        var warning = TornadoWebhooks.ParseJobEvent(Encoding.UTF8.GetBytes("""
            {"type":"job_warning","job_id":"j1","status":"warning","url":"u","error":"private","failure_kind":"private",
             "failure":{"kind":"private","message":"private","detected_by":"worker"}}
            """));
        var failedWithoutVerdict = TornadoWebhooks.ParseJobEvent(
            """{"type":"job_failed","job_id":"j2","status":"failed","url":"u","error":"Video unavailable","failure_kind":null,"failure":null}""");
        var skipped = TornadoWebhooks.ParseJobEvent(
            """{"type":"job_skipped","job_id":"j3","status":"skipped","url":"u","reason":"Audio-only Spotify episode (DRM protected) - skipped."}""");
        var batch = TornadoWebhooks.ParseJobEvent(
            """{"type":"batch_completed","batch_id":"b1","status":"finished","show_url":"s","folder":null,"total_episodes":142,"completed_episodes":140,"failed_episodes":2,"skipped_episodes":0}""");
        var progress = TornadoWebhooks.ParseJobEvent(
            """{"type":"progress","job_id":"j4","url":"u","stage":"download_complete","progress_percent":33}""");

        Assert.Equal("private", warning.FailureKind);
        Assert.Equal("worker", warning.Failure!.DetectedBy);
        Assert.Null(failedWithoutVerdict.FailureKind);
        Assert.Null(failedWithoutVerdict.Failure);
        Assert.Equal(JobWebhookEventTypes.JobSkipped, skipped.Type);
        Assert.StartsWith("Audio-only", skipped.Reason);
        Assert.Equal(140, batch.CompletedEpisodes);
        Assert.Equal(2, batch.FailedEpisodes);
        Assert.Equal("download_complete", progress.Stage);
        Assert.Equal(33.0, progress.ProgressPercent);
    }

    [Fact]
    public void OrganizationEventIsRead()
    {
        var evt = TornadoWebhooks.ParseOrganizationEvent(
            """{"event":"job.completed","delivery_id":"d-1","at":"2026-12-01T12:00:00Z","data":{"job_id":"j9","status":"Completed"}}""");

        Assert.Equal(OrganizationWebhookEventTypes.JobCompleted, evt.Event);
        Assert.Equal("d-1", evt.DeliveryId);
        Assert.Equal("j9", evt.JobId);
        Assert.Equal("Completed", evt.Data.GetProperty("status").GetString());
    }

    [Fact]
    public void InvalidBodiesThrowJsonException()
    {
        Assert.ThrowsAny<JsonException>(() => TornadoWebhooks.ParseJobEvent("not json"));
        Assert.ThrowsAny<JsonException>(() => TornadoWebhooks.ParseJobEvent("null"));
        Assert.ThrowsAny<JsonException>(() => TornadoWebhooks.ParseOrganizationEvent("[]"));
    }
}
