using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TornadoApi;

/// <summary>Status of a playlist, channel or show batch.</summary>
public enum BatchStatus
{
    /// <summary>A value this SDK version does not know. Read <see cref="Batch.RawStatus"/>.</summary>
    Unknown = 0,

    /// <summary>Created with <c>paused: true</c>, waiting for <see cref="TornadoClient.StartBatchAsync"/>.</summary>
    Paused,

    /// <summary>In progress.</summary>
    Processing,

    /// <summary>Every episode finished successfully.</summary>
    Completed,

    /// <summary>Every episode is done, but some failed or were skipped.</summary>
    Finished,
}

/// <summary>A batch, as returned by <c>GET /batch/{id}</c>.</summary>
public sealed class Batch
{
    /// <summary>Batch UUID.</summary>
    [JsonPropertyName("id")] public string Id { get; init; } = string.Empty;

    /// <summary>Original playlist, channel or Spotify show URL (historical field name).</summary>
    [JsonPropertyName("show_url")] public string? ShowUrl { get; init; }

    /// <summary>Status text as sent by the API.</summary>
    [JsonPropertyName("status")] public string? RawStatus { get; init; }

    /// <summary>Parsed <see cref="RawStatus"/>.</summary>
    [JsonIgnore]
    public BatchStatus Status => RawStatus switch
    {
        "paused" => BatchStatus.Paused,
        "processing" => BatchStatus.Processing,
        "completed" => BatchStatus.Completed,
        "finished" => BatchStatus.Finished,
        _ => BatchStatus.Unknown,
    };

    /// <summary>Folder prefix of the batch.</summary>
    [JsonPropertyName("folder")] public string? Folder { get; init; }

    /// <summary>Number of items in the batch.</summary>
    [JsonPropertyName("total_episodes")] public int TotalEpisodes { get; init; }

    /// <summary>Items completed successfully.</summary>
    [JsonPropertyName("completed_episodes")] public int CompletedEpisodes { get; init; }

    /// <summary>Items that failed, content warnings included.</summary>
    [JsonPropertyName("failed_episodes")] public int FailedEpisodes { get; init; }

    /// <summary>Items skipped (for example DRM-protected audio-only Spotify episodes).</summary>
    [JsonPropertyName("skipped_episodes")] public int SkippedEpisodes { get; init; }

    /// <summary>Job ID of each item.</summary>
    [JsonPropertyName("episode_jobs")] public IReadOnlyList<string> EpisodeJobs { get; init; } = Array.Empty<string>();

    /// <summary>Completed, failed and skipped items.</summary>
    [JsonIgnore] public int DoneEpisodes => CompletedEpisodes + FailedEpisodes + SkippedEpisodes;

    /// <summary>
    /// <see langword="true"/> when the status is <c>completed</c> or <c>finished</c>, or when
    /// completed + failed + skipped reaches the total, as documented.
    /// </summary>
    [JsonIgnore]
    public bool IsFinished => Status is BatchStatus.Completed or BatchStatus.Finished
        || (TotalEpisodes > 0 && DoneEpisodes >= TotalEpisodes);

    /// <summary>Fields this SDK version does not model.</summary>
    [JsonExtensionData] public Dictionary<string, JsonElement>? AdditionalProperties { get; set; }
}

/// <summary>One rename of <c>PATCH /batch/{id}/jobs</c>.</summary>
public sealed class BatchJobRename
{
    /// <summary>Creates a rename.</summary>
    /// <param name="jobId">Job UUID; it must belong to the batch.</param>
    /// <param name="filename">New file name, without extension.</param>
    public BatchJobRename(string jobId, string filename)
    {
        JobId = jobId;
        Filename = filename;
    }

    /// <summary>Job UUID.</summary>
    [JsonPropertyName("job_id")] public string JobId { get; }

    /// <summary>New file name, without extension.</summary>
    [JsonPropertyName("filename")] public string Filename { get; }
}

/// <summary>Response of <c>PATCH /batch/{id}/jobs</c>. Renames are applied one by one: check <see cref="Errors"/>.</summary>
public sealed class RenameBatchJobsResponse
{
    /// <summary>Number of jobs renamed.</summary>
    [JsonPropertyName("updated")] public int Updated { get; init; }

    /// <summary>One message per rename that failed.</summary>
    [JsonPropertyName("errors")] public IReadOnlyList<string> Errors { get; init; } = Array.Empty<string>();

    /// <summary>Fields this SDK version does not model.</summary>
    [JsonExtensionData] public Dictionary<string, JsonElement>? AdditionalProperties { get; set; }
}

/// <summary>Response of <c>POST /batch/{id}/start</c>.</summary>
public sealed class StartBatchResponse
{
    /// <summary>The batch UUID.</summary>
    [JsonPropertyName("batch_id")] public string? BatchId { get; init; }

    /// <summary>Jobs resumed or parked by this call; can be zero on a repeated start.</summary>
    [JsonPropertyName("started_jobs")] public int StartedJobs { get; init; }

    /// <summary>New batch status (<c>processing</c>).</summary>
    [JsonPropertyName("status")] public string? Status { get; init; }

    /// <summary>Fields this SDK version does not model.</summary>
    [JsonExtensionData] public Dictionary<string, JsonElement>? AdditionalProperties { get; set; }
}
