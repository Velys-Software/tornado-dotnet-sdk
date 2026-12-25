using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TornadoApi;

/// <summary>Response of <c>DELETE /jobs/{id}</c>.</summary>
public sealed class CancelJobResponse
{
    /// <summary>Human-readable outcome.</summary>
    [JsonPropertyName("message")] public string? Message { get; init; }

    /// <summary>The job ID.</summary>
    [JsonPropertyName("job_id")] public string? JobId { get; init; }

    /// <summary>
    /// <c>cancelled</c>: the job was still queued and will never run. <c>cancelling</c>: the job was in flight and
    /// the worker stops at its next checkpoint; poll the job for its final status.
    /// </summary>
    [JsonPropertyName("status")] public string? Status { get; init; }

    /// <summary>Fields this SDK version does not model.</summary>
    [JsonExtensionData] public Dictionary<string, JsonElement>? AdditionalProperties { get; set; }
}

/// <summary>Response of <c>POST /jobs/{id}/retry</c>.</summary>
public sealed class RetryJobResponse
{
    /// <summary>UUID of the new job.</summary>
    [JsonPropertyName("job_id")] public string? JobId { get; init; }

    /// <summary>UUID of the original job, which is left unchanged.</summary>
    [JsonPropertyName("original_job_id")] public string? OriginalJobId { get; init; }

    /// <summary>Success message.</summary>
    [JsonPropertyName("message")] public string? Message { get; init; }

    /// <summary>Informational: a requested conversion will not be applied, because re-encoding requires a paid plan.</summary>
    [JsonPropertyName("reencoding_notice")] public string? ReencodingNotice { get; init; }

    /// <summary>Fields this SDK version does not model.</summary>
    [JsonExtensionData] public Dictionary<string, JsonElement>? AdditionalProperties { get; set; }
}

/// <summary>Response of <c>DELETE /jobs/{id}/file</c>.</summary>
public sealed class DeleteJobFileResponse
{
    /// <summary>Success message.</summary>
    [JsonPropertyName("message")] public string? Message { get; init; }

    /// <summary>The job ID.</summary>
    [JsonPropertyName("job_id")] public string? JobId { get; init; }

    /// <summary>Key deleted by a single-file deletion; absent for a multi-clip job.</summary>
    [JsonPropertyName("deleted_key")] public string? DeletedKey { get; init; }

    /// <summary>Number of clip files deleted for a multi-clip job; absent for a single file.</summary>
    [JsonPropertyName("deleted_files")] public int? DeletedFiles { get; init; }

    /// <summary>Fields this SDK version does not model.</summary>
    [JsonExtensionData] public Dictionary<string, JsonElement>? AdditionalProperties { get; set; }
}
