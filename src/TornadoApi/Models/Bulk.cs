using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TornadoApi;

/// <summary>
/// Body of <c>POST /jobs/bulk</c>: up to 100 URLs sharing the same options. Requires a direct API key.
/// This route does not accept inline storage, <c>clips</c>, <c>cookies</c> or progress webhooks.
/// </summary>
public sealed class CreateBulkJobsRequest
{
    /// <summary>Creates a bulk request.</summary>
    /// <param name="jobs">The items (the API accepts up to 100).</param>
    public CreateBulkJobsRequest(IEnumerable<BulkJobItem> jobs)
    {
        ArgumentNullException.ThrowIfNull(jobs);
        Jobs = jobs.ToArray();
    }

    /// <summary>Creates a bulk request from plain URLs.</summary>
    /// <param name="urls">The URLs (the API accepts up to 100).</param>
    public CreateBulkJobsRequest(IEnumerable<string> urls)
        : this((urls ?? throw new ArgumentNullException(nameof(urls))).Select(u => new BulkJobItem(u)))
    {
    }

    /// <summary>The items.</summary>
    [JsonPropertyName("jobs")] public IReadOnlyList<BulkJobItem> Jobs { get; }

    /// <summary>Folder prefix for all jobs.</summary>
    [JsonPropertyName("folder")] public string? Folder { get; init; }

    /// <summary>Container for all jobs. The API defaults to <c>mp4</c> on this route, also for audio-only jobs.</summary>
    [JsonPropertyName("format")] public string? Format { get; init; }

    /// <summary>Video codec for all jobs.</summary>
    [JsonPropertyName("video_codec")] public string? VideoCodec { get; init; }

    /// <summary>Audio codec for all jobs.</summary>
    [JsonPropertyName("audio_codec")] public string? AudioCodec { get; init; }

    /// <summary>Audio bitrate for all jobs, <c>8k</c> to <c>512k</c>.</summary>
    [JsonPropertyName("audio_bitrate")] public string? AudioBitrate { get; init; }

    /// <summary>CRF quality for all jobs (0 to 51).</summary>
    [JsonPropertyName("video_quality")] public int? VideoQuality { get; init; }

    /// <summary>Extract audio only for all jobs; set <see cref="Format"/> explicitly.</summary>
    [JsonPropertyName("audio_only")] public bool? AudioOnly { get; init; }

    /// <summary>Download subtitles for all jobs.</summary>
    [JsonPropertyName("download_subtitles")] public bool? DownloadSubtitles { get; init; }

    /// <summary>Download thumbnails for all jobs.</summary>
    [JsonPropertyName("download_thumbnail")] public bool? DownloadThumbnail { get; init; }

    /// <summary>Quality preset for all jobs.</summary>
    [JsonPropertyName("quality_preset")] public string? QualityPreset { get; init; }

    /// <summary>Resolution preference for all jobs.</summary>
    [JsonPropertyName("max_resolution")] public string? MaxResolution { get; init; }

    /// <summary>Clip start for all jobs.</summary>
    [JsonPropertyName("clip_start")] public string? ClipStart { get; init; }

    /// <summary>Clip end for all jobs.</summary>
    [JsonPropertyName("clip_end")] public string? ClipEnd { get; init; }

    /// <summary>Live recording mode for all jobs.</summary>
    [JsonPropertyName("live_recording")] public bool? LiveRecording { get; init; }

    /// <summary>Record live streams from their start, for all jobs.</summary>
    [JsonPropertyName("live_from_start")] public bool? LiveFromStart { get; init; }

    /// <summary>Maximum recording duration in seconds, for all jobs.</summary>
    [JsonPropertyName("max_duration")] public int? MaxDuration { get; init; }

    /// <summary>Wait for scheduled streams, for all jobs.</summary>
    [JsonPropertyName("wait_for_video")] public bool? WaitForVideo { get; init; }

    /// <summary>Webhook URL used by every job; each job sends its own notification.</summary>
    [JsonPropertyName("webhook_url")] public string? WebhookUrl { get; init; }
}

/// <summary>One item of a bulk request.</summary>
public sealed class BulkJobItem
{
    /// <summary>Creates an item.</summary>
    /// <param name="url">Video URL.</param>
    public BulkJobItem(string url)
    {
        Url = url;
    }

    /// <summary>Video URL.</summary>
    [JsonPropertyName("url")] public string Url { get; }

    /// <summary>File name for this job; the video title is used when unset.</summary>
    [JsonPropertyName("filename")] public string? Filename { get; init; }
}

/// <summary>
/// Response of <c>POST /jobs/bulk</c>. <see cref="BatchId"/> only groups the jobs: it is not a
/// <c>GET /batch/{id}</c> resource. Follow each job with <see cref="TornadoClient.GetJobAsync"/>.
/// </summary>
public sealed class BulkJobsResponse
{
    /// <summary>Grouping ID, for reference only.</summary>
    [JsonPropertyName("batch_id")] public string? BatchId { get; init; }

    /// <summary>Jobs accepted. Can be lower than the number submitted when some could not be queued.</summary>
    [JsonPropertyName("total_jobs")] public int TotalJobs { get; init; }

    /// <summary>IDs of the accepted jobs.</summary>
    [JsonPropertyName("job_ids")] public IReadOnlyList<string> JobIds { get; init; } = Array.Empty<string>();

    /// <summary>
    /// Positions in the submitted jobs (from 0) of the items that could not be queued; submit them
    /// again. Empty when every item was accepted.
    /// </summary>
    [JsonPropertyName("rejected_jobs")]
    public IReadOnlyList<int> RejectedJobs
    {
        // The generated deserializer sets an absent field to null, which would discard a property initializer.
        get => _rejectedJobs ?? Array.Empty<int>();
        init => _rejectedJobs = value;
    }

    private readonly IReadOnlyList<int>? _rejectedJobs;

    /// <summary>Informational: a requested conversion will not be applied, because re-encoding requires a paid plan.</summary>
    [JsonPropertyName("reencoding_notice")] public string? ReencodingNotice { get; init; }

    /// <summary>Fields this SDK version does not model.</summary>
    [JsonExtensionData] public Dictionary<string, JsonElement>? AdditionalProperties { get; set; }
}
