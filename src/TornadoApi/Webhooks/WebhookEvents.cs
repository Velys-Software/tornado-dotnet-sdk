using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TornadoApi.Webhooks;

/// <summary>Values of <see cref="JobWebhookEvent.Type"/>.</summary>
public static class JobWebhookEventTypes
{
    /// <summary>A worker picked up the job.</summary>
    public const string JobProcessing = "job_processing";

    /// <summary>The file was delivered.</summary>
    public const string JobCompleted = "job_completed";

    /// <summary>Technical failure.</summary>
    public const string JobFailed = "job_failed";

    /// <summary>Content warning.</summary>
    public const string JobWarning = "job_warning";

    /// <summary>The job was skipped; see <see cref="JobWebhookEvent.Reason"/>.</summary>
    public const string JobSkipped = "job_skipped";

    /// <summary>Every item of a batch is done.</summary>
    public const string BatchCompleted = "batch_completed";

    /// <summary>Progress update (only with <c>enable_progress_webhook</c>).</summary>
    public const string Progress = "progress";
}

/// <summary>
/// Notification sent to the <c>webhook_url</c> of a job or batch. One class covers every <see cref="Type"/>;
/// fields that do not apply to the type are <see langword="null"/>.
/// </summary>
public sealed class JobWebhookEvent
{
    /// <summary>Event type; see <see cref="JobWebhookEventTypes"/>.</summary>
    [JsonPropertyName("type")] public string? Type { get; init; }

    /// <summary>Job UUID (job events and progress).</summary>
    [JsonPropertyName("job_id")] public string? JobId { get; init; }

    /// <summary><c>processing</c>, <c>completed</c>, <c>failed</c>, <c>warning</c>, <c>skipped</c>, or for a batch <c>completed</c>/<c>finished</c>.</summary>
    [JsonPropertyName("status")] public string? Status { get; init; }

    /// <summary>Source URL.</summary>
    [JsonPropertyName("url")] public string? Url { get; init; }

    /// <summary>Human-readable message (<c>job_processing</c>).</summary>
    [JsonPropertyName("message")] public string? Message { get; init; }

    /// <summary>Storage key of the file (<c>job_completed</c>); not a download URL.</summary>
    [JsonPropertyName("key")] public string? Key { get; init; }

    /// <summary>Delivery URL of the file; can be null.</summary>
    [JsonPropertyName("s3_url")] public string? S3Url { get; init; }

    /// <summary>Folder prefix.</summary>
    [JsonPropertyName("folder")] public string? Folder { get; init; }

    /// <summary>Title.</summary>
    [JsonPropertyName("title")] public string? Title { get; init; }

    /// <summary>Description.</summary>
    [JsonPropertyName("description")] public string? Description { get; init; }

    /// <summary>Release date, ISO 8601.</summary>
    [JsonPropertyName("release_date")] public string? ReleaseDate { get; init; }

    /// <summary>Name of the source channel, when available (<c>job_completed</c>).</summary>
    [JsonPropertyName("channel")] public string? Channel { get; init; }

    /// <summary>
    /// Set only when the delivered file does not start at the beginning of the video (<c>job_completed</c>); see
    /// <see cref="Job.ContentNotice"/>.
    /// </summary>
    [JsonPropertyName("content_notice")] public ContentNotice? ContentNotice { get; init; }

    /// <summary>
    /// Informational: a requested conversion was not applied and the file kept its source codecs (<c>job_completed</c>).
    /// </summary>
    [JsonPropertyName("reencoding_notice")] public string? ReencodingNotice { get; init; }

    /// <summary>Storage key of the subtitles.</summary>
    [JsonPropertyName("subtitle_key")] public string? SubtitleKey { get; init; }

    /// <summary>Delivery URL of the subtitles.</summary>
    [JsonPropertyName("subtitle_url")] public string? SubtitleUrl { get; init; }

    /// <summary>Storage key of the thumbnail.</summary>
    [JsonPropertyName("thumbnail_key")] public string? ThumbnailKey { get; init; }

    /// <summary>Delivery URL of the thumbnail.</summary>
    [JsonPropertyName("thumbnail_url")] public string? ThumbnailUrl { get; init; }

    /// <summary>Multi-clip job: the excerpts in request order (<c>job_completed</c>).</summary>
    [JsonPropertyName("clip_files")] public IReadOnlyList<ClipFile>? ClipFiles { get; init; }

    /// <summary>Error message (<c>job_failed</c>, <c>job_warning</c>).</summary>
    [JsonPropertyName("error")] public string? Error { get; init; }

    /// <summary>Typed outcome (<c>job_failed</c>, <c>job_warning</c>), or null when none exists.</summary>
    [JsonPropertyName("failure_kind")] public string? FailureKind { get; init; }

    /// <summary>Details of <see cref="FailureKind"/>.</summary>
    [JsonPropertyName("failure")] public JobFailure? Failure { get; init; }

    /// <summary>Why the job was skipped (<c>job_skipped</c>).</summary>
    [JsonPropertyName("reason")] public string? Reason { get; init; }

    /// <summary>Progress stage: <c>downloading</c>, <c>download_complete</c>, <c>muxing</c>, <c>mux_complete</c>, <c>uploading</c>.</summary>
    [JsonPropertyName("stage")] public string? Stage { get; init; }

    /// <summary>Progress percentage (<c>progress</c>).</summary>
    [JsonPropertyName("progress_percent")] public double? ProgressPercent { get; init; }

    /// <summary>Batch UUID (<c>batch_completed</c>).</summary>
    [JsonPropertyName("batch_id")] public string? BatchId { get; init; }

    /// <summary>Original batch URL (<c>batch_completed</c>).</summary>
    [JsonPropertyName("show_url")] public string? ShowUrl { get; init; }

    /// <summary>Items in the batch (<c>batch_completed</c>).</summary>
    [JsonPropertyName("total_episodes")] public int? TotalEpisodes { get; init; }

    /// <summary>Items completed (<c>batch_completed</c>).</summary>
    [JsonPropertyName("completed_episodes")] public int? CompletedEpisodes { get; init; }

    /// <summary>Items failed, content warnings included (<c>batch_completed</c>).</summary>
    [JsonPropertyName("failed_episodes")] public int? FailedEpisodes { get; init; }

    /// <summary>Items skipped (<c>batch_completed</c>).</summary>
    [JsonPropertyName("skipped_episodes")] public int? SkippedEpisodes { get; init; }

    /// <summary>Fields this SDK version does not model.</summary>
    [JsonExtensionData] public Dictionary<string, JsonElement>? AdditionalProperties { get; set; }
}

/// <summary>Values of <see cref="OrganizationWebhookEvent.Event"/>.</summary>
public static class OrganizationWebhookEventTypes
{
    /// <summary>A job completed.</summary>
    public const string JobCompleted = "job.completed";

    /// <summary>A job failed or ended with a warning.</summary>
    public const string JobFailed = "job.failed";
}

/// <summary>
/// Notification sent to an organization endpoint configured in the dashboard.
/// Deduplicate on <see cref="DeliveryId"/>; job fields are inside <see cref="Data"/>.
/// </summary>
public sealed class OrganizationWebhookEvent
{
    /// <summary>Event name; see <see cref="OrganizationWebhookEventTypes"/>.</summary>
    [JsonPropertyName("event")] public string? Event { get; init; }

    /// <summary>Unique delivery ID, for deduplication.</summary>
    [JsonPropertyName("delivery_id")] public string? DeliveryId { get; init; }

    /// <summary>Event time, as sent.</summary>
    [JsonPropertyName("at")] public string? At { get; init; }

    /// <summary>Job fields.</summary>
    [JsonPropertyName("data")] public JsonElement Data { get; init; }

    /// <summary>The <c>job_id</c> field of <see cref="Data"/>, when present.</summary>
    [JsonIgnore]
    public string? JobId =>
        Data.ValueKind == JsonValueKind.Object
        && Data.TryGetProperty("job_id", out var id)
        && id.ValueKind == JsonValueKind.String
            ? id.GetString()
            : null;

    /// <summary>Fields this SDK version does not model.</summary>
    [JsonExtensionData] public Dictionary<string, JsonElement>? AdditionalProperties { get; set; }
}
