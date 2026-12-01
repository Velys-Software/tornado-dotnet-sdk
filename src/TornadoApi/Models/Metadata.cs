using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TornadoApi;

/// <summary>
/// Response of <c>POST /metadata</c>. Every field can be <see langword="null"/> when the source does not expose it.
/// A successful lookup does not guarantee that a later download will succeed.
/// </summary>
public sealed class VideoMetadata
{
    /// <summary>Title.</summary>
    [JsonPropertyName("title")] public string? Title { get; init; }

    /// <summary>Duration in seconds.</summary>
    [JsonPropertyName("duration")] public double? Duration { get; init; }

    /// <summary>Width in pixels.</summary>
    [JsonPropertyName("width")] public int? Width { get; init; }

    /// <summary>Height in pixels.</summary>
    [JsonPropertyName("height")] public int? Height { get; init; }

    /// <summary>Platform name (for example <c>YouTube</c>).</summary>
    [JsonPropertyName("extractor")] public string? Extractor { get; init; }

    /// <summary>Channel or uploader name.</summary>
    [JsonPropertyName("uploader")] public string? Uploader { get; init; }

    /// <summary>Thumbnail URL.</summary>
    [JsonPropertyName("thumbnail")] public string? Thumbnail { get; init; }

    /// <summary>Description.</summary>
    [JsonPropertyName("description")] public string? Description { get; init; }

    /// <summary>Number of views.</summary>
    [JsonPropertyName("view_count")] public long? ViewCount { get; init; }

    /// <summary>Number of likes.</summary>
    [JsonPropertyName("like_count")] public long? LikeCount { get; init; }

    /// <summary>Upload date, <c>YYYYMMDD</c>.</summary>
    [JsonPropertyName("upload_date")] public string? UploadDate { get; init; }

    /// <summary>Approximate source size in bytes; not a bound on the delivered file size.</summary>
    [JsonPropertyName("filesize_approx")] public long? FilesizeApprox { get; init; }

    /// <summary>Fields this SDK version does not model.</summary>
    [JsonExtensionData] public Dictionary<string, JsonElement>? AdditionalProperties { get; set; }
}

/// <summary>Response of <c>POST /is-short</c>.</summary>
public sealed class IsShortResult
{
    /// <summary><see langword="true"/> when the video is vertical (height greater than width).</summary>
    [JsonPropertyName("is_short")] public bool IsShort { get; init; }

    /// <summary><c>short</c>, <c>video</c> or <c>live</c>.</summary>
    [JsonPropertyName("video_type")] public string? VideoType { get; init; }

    /// <summary>Width of the best available format; can be null for a live stream.</summary>
    [JsonPropertyName("width")] public int? Width { get; init; }

    /// <summary>Height of the best available format; can be null for a live stream.</summary>
    [JsonPropertyName("height")] public int? Height { get; init; }

    /// <summary>Height divided by width; above 1.0 means vertical.</summary>
    [JsonPropertyName("aspect_ratio")] public double? AspectRatio { get; init; }

    /// <summary>Duration in seconds (informational only).</summary>
    [JsonPropertyName("duration_seconds")] public long? DurationSeconds { get; init; }

    /// <summary>Fields this SDK version does not model.</summary>
    [JsonExtensionData] public Dictionary<string, JsonElement>? AdditionalProperties { get; set; }
}

/// <summary>Response of <c>GET /spotify/show/{id}/hasVideo</c>.</summary>
public sealed class SpotifyShowVideoInfo
{
    /// <summary>The show ID queried.</summary>
    [JsonPropertyName("show_id")] public string? ShowId { get; init; }

    /// <summary><see langword="true"/> when at least one episode has a video variant.</summary>
    [JsonPropertyName("has_video")] public bool HasVideo { get; init; }

    /// <summary>Episodes inspected.</summary>
    [JsonPropertyName("episodes_scanned")] public int EpisodesScanned { get; init; }

    /// <summary>Episodes listed by the show.</summary>
    [JsonPropertyName("total_episodes")] public int TotalEpisodes { get; init; }

    /// <summary>
    /// <see langword="true"/> when the answer is authoritative. When <see langword="false"/>, a negative
    /// <see cref="HasVideo"/> only covers the part inspected.
    /// </summary>
    [JsonPropertyName("determinate")] public bool Determinate { get; init; }

    /// <summary><see langword="true"/> when served from the server-side cache.</summary>
    [JsonPropertyName("cached")] public bool Cached { get; init; }

    /// <summary>Fields this SDK version does not model.</summary>
    [JsonExtensionData] public Dictionary<string, JsonElement>? AdditionalProperties { get; set; }
}
