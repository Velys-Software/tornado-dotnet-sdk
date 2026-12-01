using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

namespace TornadoApi.Internal;

/// <summary>Clock and delay used by retries and polling; replaced in tests so that no test sleeps.</summary>
internal class SdkTime
{
    public static readonly SdkTime System = new();

    public virtual DateTimeOffset UtcNow => DateTimeOffset.UtcNow;

    public virtual long GetTimestamp() => Stopwatch.GetTimestamp();

    public virtual TimeSpan GetElapsedTime(long startingTimestamp) => Stopwatch.GetElapsedTime(startingTimestamp);

    public virtual Task Delay(TimeSpan delay, CancellationToken cancellationToken) => Task.Delay(delay, cancellationToken);

    /// <summary>Random factor in [0, 1) used for retry jitter.</summary>
    public virtual double NextJitter() => Random.Shared.NextDouble();
}
