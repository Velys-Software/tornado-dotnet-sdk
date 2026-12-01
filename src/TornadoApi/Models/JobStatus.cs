using System;

namespace TornadoApi;

/// <summary>Status of a job, as documented by the API.</summary>
public enum JobStatus
{
    /// <summary>A value this SDK version does not know. Read <see cref="Job.RawStatus"/> for the text sent by the API.</summary>
    Unknown = 0,

    /// <summary>Queued, waiting for a worker.</summary>
    Pending,

    /// <summary>Being downloaded, processed or uploaded.</summary>
    Processing,

    /// <summary>Final: the file was delivered.</summary>
    Completed,

    /// <summary>Final: processing failed, or the worker refused the key at pickup. Check <see cref="Job.FailureKind"/>.</summary>
    Failed,

    /// <summary>Final: the source refused the content or the job hit a limit such as a storage quota.</summary>
    Warning,

    /// <summary>Final: deliberately not processed (DRM-protected audio-only Spotify episode, or queued too long).</summary>
    Skipped,

    /// <summary>Final: cancelled by you with <c>DELETE /jobs/{id}</c>.</summary>
    Cancelled,

    /// <summary>Final: cancelled by a Tornado API operator.</summary>
    CancelledByAdmin,
}

/// <summary>Helpers for <see cref="JobStatus"/>.</summary>
public static class JobStatusExtensions
{
    /// <summary>
    /// <see langword="true"/> for the final statuses: <c>Completed</c>, <c>Failed</c>, <c>Warning</c>,
    /// <c>Skipped</c>, <c>Cancelled</c> and <c>CancelledByAdmin</c>.
    /// </summary>
    public static bool IsTerminal(this JobStatus status) => status switch
    {
        JobStatus.Completed or JobStatus.Failed or JobStatus.Warning or JobStatus.Skipped
            or JobStatus.Cancelled or JobStatus.CancelledByAdmin => true,
        _ => false,
    };

    /// <summary>Parses the status text sent by the API. Unknown or missing values give <see cref="JobStatus.Unknown"/>.</summary>
    public static JobStatus ParseJobStatus(string? value) => value switch
    {
        "Pending" => JobStatus.Pending,
        "Processing" => JobStatus.Processing,
        "Completed" => JobStatus.Completed,
        "Failed" => JobStatus.Failed,
        "Warning" => JobStatus.Warning,
        "Skipped" => JobStatus.Skipped,
        "Cancelled" => JobStatus.Cancelled,
        "CancelledByAdmin" => JobStatus.CancelledByAdmin,
        _ => JobStatus.Unknown,
    };

    /// <summary>The value of the <c>status</c> query parameter of <c>GET /jobs</c>.</summary>
    internal static string ToQueryValue(this JobStatus status) => status switch
    {
        JobStatus.Pending => "pending",
        JobStatus.Processing => "processing",
        JobStatus.Completed => "completed",
        JobStatus.Failed => "failed",
        JobStatus.Warning => "warning",
        JobStatus.Skipped => "skipped",
        JobStatus.Cancelled => "cancelled",
        JobStatus.CancelledByAdmin => "cancelled_by_admin",
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, "This status cannot be used as a filter."),
    };
}
