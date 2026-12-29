using System;

namespace TornadoApi;

/// <summary>
/// Polling settings for <see cref="TornadoClient.WaitForJobAsync"/> and <see cref="TornadoClient.WaitForBatchAsync"/>.
/// </summary>
public sealed class WaitOptions
{
    /// <summary>
    /// Time between two status requests. Defaults to 3 seconds for a job and 10 seconds for a batch.
    /// </summary>
    public TimeSpan? PollInterval { get; set; }

    /// <summary>
    /// Maximum time to wait before <see cref="TornadoWaitTimeoutException"/> is thrown.
    /// Defaults to 1 hour for a job and 6 hours for a batch.
    /// Use <see cref="System.Threading.Timeout.InfiniteTimeSpan"/> to wait without a limit.
    /// The limit also cuts a status request in progress (one started near the end has half a second to answer) and its
    /// retries; the error of that request is then the <see cref="Exception.InnerException"/>.
    /// </summary>
    public TimeSpan? Timeout { get; set; }
}
