using System;
using System.Diagnostics;
using System.Text.Json.Serialization;

namespace TornadoApi;

/// <summary>
/// Settings for <see cref="TornadoClient"/>. The client copies these values when it is created;
/// changing the options afterwards has no effect on an existing client.
/// </summary>
[DebuggerDisplay("{ToString(),nq}")]
public sealed class TornadoClientOptions
{
    /// <summary>The API base address: <c>https://api.tornadoapi.io</c>.</summary>
    public static readonly Uri DefaultBaseAddress = new("https://api.tornadoapi.io/");

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private string _apiKey = string.Empty;

    /// <summary>
    /// The API key, sent in the <c>x-api-key</c> header. The SDK never writes it to a log,
    /// an exception message or the result of <see cref="ToString"/>.
    /// </summary>
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    [JsonIgnore]
    public string ApiKey
    {
        get => _apiKey;
        set => _apiKey = value ?? string.Empty;
    }

    /// <summary>The API base address. Defaults to <see cref="DefaultBaseAddress"/>.</summary>
    public Uri BaseAddress { get; set; } = DefaultBaseAddress;

    /// <summary>
    /// Time allowed for one HTTP attempt (sending the request and reading the response).
    /// Defaults to 30 seconds. Use <see cref="System.Threading.Timeout.InfiniteTimeSpan"/> to disable it.
    /// Creating the batch of a large playlist, channel or show can take minutes: allow more time for it.
    /// </summary>
    public TimeSpan RequestTimeout { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Number of extra attempts after a retryable failure (429, 5xx, timeout, connection error).
    /// Defaults to 3. Set to 0 to disable retries.
    /// </summary>
    public int MaxRetries { get; set; } = 3;

    /// <summary>
    /// Wait before the first retry. Each later retry waits twice as long, plus up to 20 % of random
    /// jitter, capped by <see cref="MaxRetryDelay"/>. A <c>Retry-After</c> value from the API is a
    /// minimum: the client never waits less. Defaults to 1 second.
    /// </summary>
    public TimeSpan InitialRetryDelay { get; set; } = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Longest wait between two attempts. When the API asks for a longer <c>Retry-After</c>, the client
    /// does not retry and throws the error, with <see cref="TornadoApiException.RetryAfter"/> set.
    /// Defaults to 60 seconds.
    /// </summary>
    public TimeSpan MaxRetryDelay { get; set; } = TimeSpan.FromSeconds(60);

    /// <summary>
    /// Calls that create jobs (<c>POST /jobs</c>, <c>POST /jobs/bulk</c>, <c>POST /jobs/{id}/retry</c>)
    /// are always retried on 429 and on a 503 with <c>Retry-After</c>. On any other 5xx, on a timeout or on a
    /// connection error they are retried only when this is <see langword="true"/>, because the API documents that
    /// such a failure can follow a job that was already created. Each retry can then create and bill another job.
    /// Once a 2xx status has arrived, they are never sent again. Defaults to <see langword="false"/>.
    /// </summary>
    public bool RetryJobCreationOnServerError { get; set; }

    /// <summary>Describes the options without revealing the API key.</summary>
    public override string ToString() =>
        $"TornadoClientOptions {{ BaseAddress = {BaseAddress}, ApiKey = {(_apiKey.Length == 0 ? "<not set>" : "***")}, " +
        $"RequestTimeout = {RequestTimeout}, MaxRetries = {MaxRetries}, InitialRetryDelay = {InitialRetryDelay}, " +
        $"MaxRetryDelay = {MaxRetryDelay}, RetryJobCreationOnServerError = {RetryJobCreationOnServerError} }}";
}
