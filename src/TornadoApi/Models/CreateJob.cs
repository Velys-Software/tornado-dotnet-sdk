using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TornadoApi;

/// <summary>
/// Body of <c>POST /jobs</c>. Only <see cref="Url"/> is required; unset options are omitted and the API
/// applies its defaults.
/// </summary>
/// <remarks>
/// A URL with a genuine YouTube playlist ID (<c>list=PL…</c>, <c>UU…</c>, <c>OL…</c>), a YouTube channel URL or a
/// Spotify show URL creates a whole batch, not one job. See <see cref="CreateJobResponse.IsBatch"/>.
/// </remarks>
public sealed class CreateJobRequest
{
    /// <summary>Creates a request for <paramref name="url"/>.</summary>
    /// <param name="url">The video, playlist, channel or show URL.</param>
    public CreateJobRequest(string url)
    {
        Url = url;
    }

    /// <summary>The video, playlist, channel or show URL.</summary>
    [JsonPropertyName("url")] public string Url { get; }

    /// <summary>Container: <c>mp4</c>, <c>mkv</c>, <c>webm</c>, <c>mov</c>, <c>m4a</c>, <c>mp3</c>, <c>ogg</c>, <c>opus</c>.</summary>
    [JsonPropertyName("format")] public string? Format { get; init; }

    /// <summary>Video codec: <c>copy</c>, <c>h264</c>, <c>h265</c>/<c>hevc</c>, <c>vp9</c>, <c>vp8</c>.</summary>
    [JsonPropertyName("video_codec")] public string? VideoCodec { get; init; }

    /// <summary>Audio codec: <c>copy</c>, <c>aac</c>, <c>opus</c>, <c>mp3</c>, <c>vorbis</c>.</summary>
    [JsonPropertyName("audio_codec")] public string? AudioCodec { get; init; }

    /// <summary>Audio bitrate when transcoding: <c>64k</c>, <c>128k</c>, <c>192k</c>, <c>256k</c>, <c>320k</c>.</summary>
    [JsonPropertyName("audio_bitrate")] public string? AudioBitrate { get; init; }

    /// <summary>CRF quality, 0 to 51 (lower is better). Used only when the video codec is not <c>copy</c>.</summary>
    [JsonPropertyName("video_quality")] public int? VideoQuality { get; init; }

    /// <summary>File name without extension (max 255 characters; no <c>..</c>, <c>/</c>, <c>\</c> or null byte).</summary>
    [JsonPropertyName("filename")] public string? Filename { get; init; }

    /// <summary>Folder prefix in the storage (max 200 characters).</summary>
    [JsonPropertyName("folder")] public string? Folder { get; init; }

    /// <summary>URL that receives the job notifications by <c>POST</c>.</summary>
    [JsonPropertyName("webhook_url")] public string? WebhookUrl { get; init; }

    /// <summary>Extract the audio track only.</summary>
    [JsonPropertyName("audio_only")] public bool? AudioOnly { get; init; }

    /// <summary>Download subtitles when available.</summary>
    [JsonPropertyName("download_subtitles")] public bool? DownloadSubtitles { get; init; }

    /// <summary>Download the thumbnail. The API documents that YouTube jobs may not produce one.</summary>
    [JsonPropertyName("download_thumbnail")] public bool? DownloadThumbnail { get; init; }

    /// <summary>Quality preset overriding <see cref="VideoQuality"/>: <c>highest</c>, <c>high</c>, <c>medium</c>, <c>low</c>, <c>lowest</c>.</summary>
    [JsonPropertyName("quality_preset")] public string? QualityPreset { get; init; }

    /// <summary>Resolution preference: <c>best</c>, <c>lowest</c>, <c>2160</c>, <c>1440</c>, <c>1080</c>, <c>720</c>, <c>480</c>, <c>360</c>, <c>240</c>, <c>144</c>.</summary>
    [JsonPropertyName("max_resolution")] public string? MaxResolution { get; init; }

    /// <summary>Clip start: <c>HH:MM:SS</c>, <c>MM:SS</c> or seconds.</summary>
    [JsonPropertyName("clip_start")] public string? ClipStart { get; init; }

    /// <summary>Clip end: <c>HH:MM:SS</c>, <c>MM:SS</c> or seconds; after <see cref="ClipStart"/>.</summary>
    [JsonPropertyName("clip_end")] public string? ClipEnd { get; init; }

    /// <summary>1 to 100 ranges delivered as separate files from one download. Exclusive with <see cref="ClipStart"/>/<see cref="ClipEnd"/>.</summary>
    [JsonPropertyName("clips")] public IReadOnlyList<ClipRange>? Clips { get; init; }

    /// <summary>Live stream recording mode (auto-detected for live URLs).</summary>
    [JsonPropertyName("live_recording")] public bool? LiveRecording { get; init; }

    /// <summary>For a live stream: record from the beginning instead of the live point.</summary>
    [JsonPropertyName("live_from_start")] public bool? LiveFromStart { get; init; }

    /// <summary>Maximum recording duration in seconds.</summary>
    [JsonPropertyName("max_duration")] public int? MaxDuration { get; init; }

    /// <summary>Wait for a scheduled stream to start.</summary>
    [JsonPropertyName("wait_for_video")] public bool? WaitForVideo { get; init; }

    /// <summary>Send progress notifications to <see cref="WebhookUrl"/> during processing.</summary>
    [JsonPropertyName("enable_progress_webhook")] public bool? EnableProgressWebhook { get; init; }

    /// <summary>Inline storage credentials for this job. Exclusive with <see cref="StorageProvider"/>.</summary>
    [JsonPropertyName("storage")] public InlineStorage? Storage { get; init; }

    /// <summary>Deliver to one of your saved destinations, selected by provider. Exclusive with <see cref="Storage"/>.</summary>
    [JsonPropertyName("storage_provider")] public StorageProvider? StorageProvider { get; init; }

    /// <summary>Spotify show batches only: create the batch paused (see <see cref="TornadoClient.StartBatchAsync"/>).</summary>
    [JsonPropertyName("paused")] public bool? Paused { get; init; }

    /// <summary>
    /// Netscape <c>cookies.txt</c> export of an age-verified YouTube account, for one age-restricted YouTube
    /// video only (max 64 KiB). Never logged by the SDK.
    /// </summary>
    [JsonPropertyName("cookies")] public string? Cookies { get; init; }
}

/// <summary>One range of a multi-clip job (<see cref="CreateJobRequest.Clips"/>).</summary>
public sealed class ClipRange
{
    /// <summary>Creates a range.</summary>
    /// <param name="clipStart">Start: seconds, <c>MM:SS</c> or <c>HH:MM:SS</c>.</param>
    /// <param name="clipEnd">End: seconds, <c>MM:SS</c> or <c>HH:MM:SS</c>.</param>
    public ClipRange(string clipStart, string clipEnd)
    {
        ClipStart = clipStart;
        ClipEnd = clipEnd;
    }

    /// <summary>Start of the range.</summary>
    [JsonPropertyName("clip_start")] public string ClipStart { get; }

    /// <summary>End of the range.</summary>
    [JsonPropertyName("clip_end")] public string ClipEnd { get; }
}

/// <summary>
/// Response of <c>POST /jobs</c>: either one job (<see cref="JobId"/>) or a batch (<see cref="BatchId"/>) created
/// from a Spotify show, a YouTube playlist or a YouTube channel.
/// </summary>
public sealed class CreateJobResponse
{
    /// <summary>The job UUID, for a single video.</summary>
    [JsonPropertyName("job_id")] public string? JobId { get; init; }

    /// <summary>The batch UUID, when the URL created a batch.</summary>
    [JsonPropertyName("batch_id")] public string? BatchId { get; init; }

    /// <summary>Spotify show: number of episodes.</summary>
    [JsonPropertyName("total_episodes")] public int? TotalEpisodes { get; init; }

    /// <summary>Spotify show: whether the batch was created paused.</summary>
    [JsonPropertyName("paused")] public bool? Paused { get; init; }

    /// <summary>Spotify show: episodes with their job IDs.</summary>
    [JsonPropertyName("episodes")] public IReadOnlyList<BatchEpisode>? Episodes { get; init; }

    /// <summary>Spotify show: job ID of each episode.</summary>
    [JsonPropertyName("episode_jobs")] public IReadOnlyList<string>? EpisodeJobs { get; init; }

    /// <summary>YouTube playlist or channel: number of videos.</summary>
    [JsonPropertyName("total_videos")] public int? TotalVideos { get; init; }

    /// <summary>YouTube playlist or channel: job ID of each video.</summary>
    [JsonPropertyName("video_jobs")] public IReadOnlyList<string>? VideoJobs { get; init; }

    /// <summary>YouTube channel: channel ID.</summary>
    [JsonPropertyName("channel_id")] public string? ChannelId { get; init; }

    /// <summary>YouTube channel: uploads playlist ID.</summary>
    [JsonPropertyName("playlist_id")] public string? PlaylistId { get; init; }

    /// <summary><see langword="true"/> when the URL created a batch rather than a single job.</summary>
    [JsonIgnore] public bool IsBatch => BatchId is not null;

    /// <summary>Every job ID created by this request: the single job, or all jobs of the batch.</summary>
    [JsonIgnore]
    public IReadOnlyList<string> JobIds =>
        EpisodeJobs ?? VideoJobs ?? (JobId is null ? Array.Empty<string>() : new[] { JobId });

    /// <summary>Informational: a requested conversion will not be applied, because re-encoding requires a paid plan.</summary>
    [JsonPropertyName("reencoding_notice")] public string? ReencodingNotice { get; init; }

    /// <summary>Fields this SDK version does not model.</summary>
    [JsonExtensionData] public Dictionary<string, JsonElement>? AdditionalProperties { get; set; }
}

/// <summary>An episode of a Spotify show batch.</summary>
public sealed class BatchEpisode
{
    /// <summary>Job UUID of the episode.</summary>
    [JsonPropertyName("job_id")] public string? JobId { get; init; }

    /// <summary>Episode URL.</summary>
    [JsonPropertyName("url")] public string? Url { get; init; }

    /// <summary>Episode title.</summary>
    [JsonPropertyName("title")] public string? Title { get; init; }

    /// <summary>Episode description (absent in paused mode).</summary>
    [JsonPropertyName("description")] public string? Description { get; init; }

    /// <summary>Release date (absent in paused mode).</summary>
    [JsonPropertyName("release_date")] public string? ReleaseDate { get; init; }
}
