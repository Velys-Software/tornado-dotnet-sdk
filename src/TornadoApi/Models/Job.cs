using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TornadoApi;

/// <summary>
/// A job, as returned by <c>GET /jobs/{id}</c> and in the list of <c>GET /jobs</c>.
/// Active jobs carry only the base fields; metrics and echoed options appear once the job is persisted.
/// Fields with no value are <see langword="null"/>.
/// </summary>
public sealed class Job
{
    /// <summary>Job UUID.</summary>
    [JsonPropertyName("id")] public string Id { get; init; } = string.Empty;

    /// <summary>Source URL.</summary>
    [JsonPropertyName("url")] public string? Url { get; init; }

    /// <summary>Status text as sent by the API (for example <c>Processing</c>).</summary>
    [JsonPropertyName("status")] public string? RawStatus { get; init; }

    /// <summary>Parsed <see cref="RawStatus"/>.</summary>
    [JsonIgnore] public JobStatus Status => JobStatusExtensions.ParseJobStatus(RawStatus);

    /// <summary><see langword="true"/> when <see cref="Status"/> is final.</summary>
    [JsonIgnore] public bool IsTerminal => Status.IsTerminal();

    /// <summary>Signed download URL (when <c>Completed</c>). Use it unchanged, including its query string; it expires.</summary>
    [JsonPropertyName("s3_url")] public string? S3Url { get; init; }

    /// <summary>Storage object key (returned by <c>GET /jobs</c> when completed).</summary>
    [JsonPropertyName("s3_key")] public string? S3Key { get; init; }

    /// <summary>Signed URL of the subtitles, when available.</summary>
    [JsonPropertyName("subtitle_url")] public string? SubtitleUrl { get; init; }

    /// <summary>Signed URL of the thumbnail, when <c>download_thumbnail</c> was enabled.</summary>
    [JsonPropertyName("thumbnail_url")] public string? ThumbnailUrl { get; init; }

    /// <summary>Error message (for <c>Failed</c>, <c>Warning</c> or <c>Skipped</c>). The text can change; branch on <see cref="FailureKind"/>.</summary>
    [JsonPropertyName("error")] public string? Error { get; init; }

    /// <summary><c>error</c> or <c>warning</c>, present when the job has an <see cref="Error"/>.</summary>
    [JsonPropertyName("error_type")] public string? ErrorType { get; init; }

    /// <summary>
    /// Stable machine-readable class of the outcome, set only when the cause is certain: for example
    /// <c>geo_blocked</c>, <c>private</c>, <c>age_restricted</c>, <c>live_upcoming</c>,
    /// <c>destination_permission</c>, <c>budget_paused</c>.
    /// </summary>
    [JsonPropertyName("failure_kind")] public string? FailureKind { get; init; }

    /// <summary>Details of <see cref="FailureKind"/>, when it is set.</summary>
    [JsonPropertyName("failure")] public JobFailure? Failure { get; init; }

    /// <summary>Progress label for display (for example <c>Queued</c>, <c>Downloading</c>). New labels can appear; use <see cref="Status"/> for decisions.</summary>
    [JsonPropertyName("step")] public string? Step { get; init; }

    /// <summary>Informational: a requested conversion was not applied and the file kept its source codecs.</summary>
    [JsonPropertyName("reencoding_notice")] public string? ReencodingNotice { get; init; }

    /// <summary>
    /// Set only on a <c>Completed</c> job whose file does not start at the beginning of the video, because the first
    /// part of the live replay could not be retrieved.
    /// </summary>
    [JsonPropertyName("content_notice")] public ContentNotice? ContentNotice { get; init; }

    /// <summary>Title from the source platform.</summary>
    [JsonPropertyName("title")] public string? Title { get; init; }

    /// <summary>Description from the source platform.</summary>
    [JsonPropertyName("description")] public string? Description { get; init; }

    /// <summary>Release or upload date, ISO 8601.</summary>
    [JsonPropertyName("release_date")] public string? ReleaseDate { get; init; }

    /// <summary>Folder prefix given at creation.</summary>
    [JsonPropertyName("folder")] public string? Folder { get; init; }

    /// <summary>Requested resolution preference (for example <c>720</c>, <c>lowest</c>).</summary>
    [JsonPropertyName("requested_quality")] public string? RequestedQuality { get; init; }

    /// <summary>Delivered resolution as the shorter dimension (for example <c>1080p</c>); null for audio-only jobs.</summary>
    [JsonPropertyName("actual_quality")] public string? ActualQuality { get; init; }

    /// <summary>Batch UUID when the job belongs to a playlist, channel or show batch.</summary>
    [JsonPropertyName("batch_id")] public string? BatchId { get; init; }

    /// <summary>For a job created with <c>clips</c>: one entry per delivered excerpt, in request order.</summary>
    [JsonPropertyName("clip_files")] public IReadOnlyList<ClipFile>? ClipFiles { get; init; }

    /// <summary>File size in bytes (sum of all excerpts for a multi-clip job).</summary>
    [JsonPropertyName("file_size")] public long? FileSize { get; init; }

    /// <summary>Download speed in MB/s.</summary>
    [JsonPropertyName("download_speed_mbps")] public double? DownloadSpeedMbps { get; init; }

    /// <summary>Upload speed in MB/s.</summary>
    [JsonPropertyName("upload_speed_mbps")] public double? UploadSpeedMbps { get; init; }

    /// <summary>Metadata extraction duration, in milliseconds.</summary>
    [JsonPropertyName("extract_duration_ms")] public long? ExtractDurationMs { get; init; }

    /// <summary>Download stage duration, in milliseconds.</summary>
    [JsonPropertyName("download_duration_ms")] public long? DownloadDurationMs { get; init; }

    /// <summary>Mux stage duration, in milliseconds.</summary>
    [JsonPropertyName("mux_duration_ms")] public long? MuxDurationMs { get; init; }

    /// <summary>Upload stage duration, in milliseconds.</summary>
    [JsonPropertyName("upload_duration_ms")] public long? UploadDurationMs { get; init; }

    /// <summary>Total pipeline duration, in milliseconds.</summary>
    [JsonPropertyName("total_duration_ms")] public long? TotalDurationMs { get; init; }

    /// <summary>Pre-check duration, in milliseconds.</summary>
    [JsonPropertyName("precheck_duration_ms")] public long? PrecheckDurationMs { get; init; }

    /// <summary>Time waiting for the IO semaphore, in milliseconds.</summary>
    [JsonPropertyName("io_wait_ms")] public long? IoWaitMs { get; init; }

    /// <summary>Time waiting for the CPU semaphore, in milliseconds.</summary>
    [JsonPropertyName("cpu_wait_ms")] public long? CpuWaitMs { get; init; }

    /// <summary>Time waiting for the upload semaphore, in milliseconds.</summary>
    [JsonPropertyName("upload_wait_ms")] public long? UploadWaitMs { get; init; }

    /// <summary>Subtitle download duration, in milliseconds.</summary>
    [JsonPropertyName("subtitle_duration_ms")] public long? SubtitleDurationMs { get; init; }

    /// <summary>File move duration, in milliseconds.</summary>
    [JsonPropertyName("file_move_ms")] public long? FileMoveMs { get; init; }

    /// <summary>Time spent waiting in the queue, in milliseconds.</summary>
    [JsonPropertyName("queue_wait_ms")] public long? QueueWaitMs { get; init; }

    /// <summary>Video codec of the source stream (for example <c>avc1</c>).</summary>
    [JsonPropertyName("native_video_codec")] public string? NativeVideoCodec { get; init; }

    /// <summary>Audio codec of the source stream (for example <c>mp4a</c>).</summary>
    [JsonPropertyName("native_audio_codec")] public string? NativeAudioCodec { get; init; }

    /// <summary>Download path that delivered the file: <c>primary</c>, <c>primary_alt</c>, <c>fallback_1</c>, <c>fallback_2</c>, <c>fallback_3</c> or <c>other</c>.</summary>
    [JsonPropertyName("download_strategy")] public string? DownloadStrategy { get; init; }

    /// <summary>Download attempts across all strategies.</summary>
    [JsonPropertyName("cascade_total_attempts")] public int? CascadeTotalAttempts { get; init; }

    /// <summary>Download retries.</summary>
    [JsonPropertyName("download_retries")] public int? DownloadRetries { get; init; }

    /// <summary>Upload retries.</summary>
    [JsonPropertyName("upload_retries")] public int? UploadRetries { get; init; }

    /// <summary>Webhook delivery status, when <c>webhook_url</c> was set.</summary>
    [JsonPropertyName("webhook_status")] public string? WebhookStatus { get; init; }

    /// <summary>Creation time in milliseconds since the Unix epoch.</summary>
    [JsonPropertyName("created_at")] public long? CreatedAtUnixMs { get; init; }

    /// <summary>Completion time in milliseconds since the Unix epoch.</summary>
    [JsonPropertyName("finished_at")] public long? FinishedAtUnixMs { get; init; }

    /// <summary><see cref="CreatedAtUnixMs"/> as a UTC date.</summary>
    [JsonIgnore] public DateTimeOffset? CreatedAt => CreatedAtUnixMs is { } ms ? DateTimeOffset.FromUnixTimeMilliseconds(ms) : null;

    /// <summary><see cref="FinishedAtUnixMs"/> as a UTC date.</summary>
    [JsonIgnore] public DateTimeOffset? FinishedAt => FinishedAtUnixMs is { } ms ? DateTimeOffset.FromUnixTimeMilliseconds(ms) : null;

    /// <summary>Echoed request option: output container.</summary>
    [JsonPropertyName("format")] public string? Format { get; init; }

    /// <summary>Echoed request option: video codec.</summary>
    [JsonPropertyName("video_codec")] public string? VideoCodec { get; init; }

    /// <summary>Echoed request option: audio codec.</summary>
    [JsonPropertyName("audio_codec")] public string? AudioCodec { get; init; }

    /// <summary>Echoed request option: audio bitrate.</summary>
    [JsonPropertyName("audio_bitrate")] public string? AudioBitrate { get; init; }

    /// <summary>Echoed request option: CRF video quality.</summary>
    [JsonPropertyName("video_quality")] public int? VideoQuality { get; init; }

    /// <summary>Echoed request option: file name.</summary>
    [JsonPropertyName("filename")] public string? Filename { get; init; }

    /// <summary>Echoed request option: audio only.</summary>
    [JsonPropertyName("audio_only")] public bool? AudioOnly { get; init; }

    /// <summary>Echoed request option: subtitles requested.</summary>
    [JsonPropertyName("download_subtitles")] public bool? DownloadSubtitles { get; init; }

    /// <summary>Echoed request option: thumbnail requested.</summary>
    [JsonPropertyName("download_thumbnail")] public bool? DownloadThumbnail { get; init; }

    /// <summary>Echoed request option: quality preset.</summary>
    [JsonPropertyName("quality_preset")] public string? QualityPreset { get; init; }

    /// <summary>Echoed request option: resolution preference.</summary>
    [JsonPropertyName("max_resolution")] public string? MaxResolution { get; init; }

    /// <summary>Echoed request option: clip start.</summary>
    [JsonPropertyName("clip_start")] public string? ClipStart { get; init; }

    /// <summary>Echoed request option: clip end.</summary>
    [JsonPropertyName("clip_end")] public string? ClipEnd { get; init; }

    /// <summary>Echoed request option: live recording.</summary>
    [JsonPropertyName("live_recording")] public bool? LiveRecording { get; init; }

    /// <summary>Echoed request option: record a live stream from its start.</summary>
    [JsonPropertyName("live_from_start")] public bool? LiveFromStart { get; init; }

    /// <summary>Echoed request option: maximum recording duration, in seconds.</summary>
    [JsonPropertyName("max_duration")] public long? MaxDuration { get; init; }

    /// <summary>Echoed request option: wait for a scheduled stream.</summary>
    [JsonPropertyName("wait_for_video")] public bool? WaitForVideo { get; init; }

    /// <summary>Echoed request option: progress webhooks.</summary>
    [JsonPropertyName("enable_progress_webhook")] public bool? EnableProgressWebhook { get; init; }

    /// <summary>Fields returned by the API that this SDK version does not model (for example <c>webhook_attempts</c>).</summary>
    [JsonExtensionData] public Dictionary<string, JsonElement>? AdditionalProperties { get; set; }
}

/// <summary>Details of a typed outcome (<see cref="Job.FailureKind"/>).</summary>
public sealed class JobFailure
{
    /// <summary>Same value as <see cref="Job.FailureKind"/>.</summary>
    [JsonPropertyName("kind")] public string? Kind { get; init; }

    /// <summary>Same text as <see cref="Job.Error"/>.</summary>
    [JsonPropertyName("message")] public string? Message { get; init; }

    /// <summary>Where the cause was established, for example <c>precheck</c>, <c>destination</c> or <c>worker</c>.</summary>
    [JsonPropertyName("detected_by")] public string? DetectedBy { get; init; }

    /// <summary><c>geo_blocked</c> only: ISO country codes where the video is available.</summary>
    [JsonPropertyName("allowed_countries")] public IReadOnlyList<string>? AllowedCountries { get; init; }

    /// <summary><c>geo_blocked</c> only: ISO country codes where the video is blocked.</summary>
    [JsonPropertyName("blocked_countries")] public IReadOnlyList<string>? BlockedCountries { get; init; }

    /// <summary><c>live_upcoming</c> only: scheduled start, Unix seconds UTC.</summary>
    [JsonPropertyName("scheduled_start_unix")] public long? ScheduledStartUnix { get; init; }

    /// <summary>Fields this SDK version does not model.</summary>
    [JsonExtensionData] public Dictionary<string, JsonElement>? AdditionalProperties { get; set; }
}

/// <summary>What is missing from the file of a <c>Completed</c> job (<see cref="Job.ContentNotice"/>).</summary>
public sealed class ContentNotice
{
    /// <summary><c>beginning_unavailable</c>: the file does not start at the beginning of the video.</summary>
    [JsonPropertyName("code")] public string? Code { get; init; }

    /// <summary>English sentence for humans. Read the other fields instead of parsing it.</summary>
    [JsonPropertyName("message")] public string? Message { get; init; }

    /// <summary>Estimated position in the video, in seconds, at which the file starts.</summary>
    [JsonPropertyName("estimated_start_seconds")] public double? EstimatedStartSeconds { get; init; }

    /// <summary>
    /// Number of the first segment served by the source (0 is the beginning of the video). An estimate when
    /// <see cref="DeliveredSeconds"/> is set.
    /// </summary>
    [JsonPropertyName("first_served_segment")] public long? FirstServedSegment { get; init; }

    /// <summary>
    /// Measured duration of the file, in seconds. Set only when the source is still processing a live replay and
    /// serves just its end: the file is then much shorter than the video.
    /// </summary>
    [JsonPropertyName("delivered_seconds")] public double? DeliveredSeconds { get; init; }

    /// <summary>Duration of the video announced by the source, in seconds. Set with <see cref="DeliveredSeconds"/> only.</summary>
    [JsonPropertyName("source_duration_seconds")] public long? SourceDurationSeconds { get; init; }

    /// <summary>Fields this SDK version does not model.</summary>
    [JsonExtensionData] public Dictionary<string, JsonElement>? AdditionalProperties { get; set; }
}

/// <summary>One excerpt of a multi-clip job.</summary>
public sealed class ClipFile
{
    /// <summary>Start timestamp of the excerpt.</summary>
    [JsonPropertyName("clip_start")] public string? ClipStart { get; init; }

    /// <summary>End timestamp of the excerpt.</summary>
    [JsonPropertyName("clip_end")] public string? ClipEnd { get; init; }

    /// <summary>Storage object key.</summary>
    [JsonPropertyName("s3_key")] public string? S3Key { get; init; }

    /// <summary>Signed download URL of the excerpt.</summary>
    [JsonPropertyName("s3_url")] public string? S3Url { get; init; }

    /// <summary>Size of the excerpt in bytes.</summary>
    [JsonPropertyName("file_size")] public long? FileSize { get; init; }
}

/// <summary>A page of jobs from <c>GET /jobs</c>, newest first.</summary>
public sealed class JobList
{
    /// <summary>Jobs of this page.</summary>
    [JsonPropertyName("jobs")] public IReadOnlyList<Job> Jobs { get; init; } = Array.Empty<Job>();

    /// <summary>Matching jobs for the key and status filter, before pagination.</summary>
    [JsonPropertyName("total")] public long Total { get; init; }

    /// <summary>Page size applied.</summary>
    [JsonPropertyName("limit")] public int Limit { get; init; }

    /// <summary>Number of jobs skipped.</summary>
    [JsonPropertyName("offset")] public int Offset { get; init; }
}

/// <summary>Query parameters of <c>GET /jobs</c>. Unset values use the API defaults (limit 20, offset 0, all statuses).</summary>
public sealed class ListJobsOptions
{
    /// <summary>Page size. The API caps values above 100 and refuses zero or negative values.</summary>
    public int? Limit { get; set; }

    /// <summary>Number of jobs to skip.</summary>
    public int? Offset { get; set; }

    /// <summary>Return only jobs with this status.</summary>
    public JobStatus? Status { get; set; }
}
