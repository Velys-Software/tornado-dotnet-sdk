using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using System.Threading;
using System.Threading.Tasks;
using TornadoApi.Internal;

namespace TornadoApi;

/// <summary>
/// Client for Tornado API (<c>https://api.tornadoapi.io</c>). Thread-safe: create one instance and reuse it.
/// </summary>
/// <remarks>
/// Every call retries 429 responses and, for calls that do not create jobs, 5xx responses, timeouts and
/// connection errors, with growing waits that honour <c>Retry-After</c>. See <see cref="TornadoClientOptions"/>.
/// </remarks>
public sealed class TornadoClient : IDisposable
{
    /// <summary>Version of this SDK.</summary>
    public const string SdkVersion = "0.1.0";

    /// <summary>The <c>User-Agent</c> sent with every request. The API's edge protection refuses requests without a recognizable one.</summary>
    public const string UserAgent = "tornado-sdk-dotnet/" + SdkVersion;

    private const string ApiKeyHeader = "x-api-key";
    private static readonly TimeSpan DefaultJobPollInterval = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan DefaultJobWaitTimeout = TimeSpan.FromHours(1);
    private static readonly TimeSpan DefaultBatchPollInterval = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan DefaultBatchWaitTimeout = TimeSpan.FromHours(6);
    private static readonly MediaTypeWithQualityHeaderValue AcceptJson = new("application/json");

    private readonly HttpClient _http;
    private readonly bool _ownsHttpClient;
    private readonly string _apiKey;
    private readonly Uri _baseAddress;
    private readonly TimeSpan _requestTimeout;
    private readonly int _maxRetries;
    private readonly TimeSpan _initialRetryDelay;
    private readonly TimeSpan _maxRetryDelay;
    private readonly bool _retryJobCreationOnServerError;
    private readonly SdkTime _time;
    private int _disposed;

    /// <summary>Creates a client for the production API with default settings.</summary>
    /// <param name="apiKey">Your API key.</param>
    public TornadoClient(string apiKey)
        : this(new TornadoClientOptions { ApiKey = apiKey })
    {
    }

    /// <summary>Creates a client with the given settings and an <see cref="HttpClient"/> owned by the client.</summary>
    /// <param name="options">Settings; <see cref="TornadoClientOptions.ApiKey"/> is required.</param>
    public TornadoClient(TornadoClientOptions options)
        : this(options, httpClient: null)
    {
    }

    /// <summary>
    /// Creates a client that sends requests through <paramref name="httpClient"/> (for example one from
    /// <c>IHttpClientFactory</c>). The client does not dispose an <see cref="HttpClient"/> it did not create and
    /// does not change its default headers.
    /// </summary>
    /// <remarks>
    /// Turn off <c>AllowAutoRedirect</c> on its handler: .NET sends the API key header again to the target of a
    /// redirect, even on another host. Its <see cref="HttpClient.Timeout"/> (100 seconds by default) still applies
    /// to each attempt when it is shorter than <see cref="TornadoClientOptions.RequestTimeout"/>.
    /// </remarks>
    /// <param name="options">Settings; <see cref="TornadoClientOptions.ApiKey"/> is required.</param>
    /// <param name="httpClient">The HTTP client to use, or <see langword="null"/> to create one.</param>
    public TornadoClient(TornadoClientOptions options, HttpClient? httpClient)
        : this(options, httpClient, SdkTime.System)
    {
    }

    internal TornadoClient(TornadoClientOptions options, HttpClient? httpClient, SdkTime time)
    {
        ArgumentNullException.ThrowIfNull(options);
        ValidateApiKey(options.ApiKey);
        if (options.BaseAddress is not { IsAbsoluteUri: true } baseAddress
            || (baseAddress.Scheme != Uri.UriSchemeHttps && baseAddress.Scheme != Uri.UriSchemeHttp))
        {
            throw new ArgumentException("BaseAddress must be an absolute http or https URI.", nameof(options));
        }

        if (options.RequestTimeout <= TimeSpan.Zero && options.RequestTimeout != Timeout.InfiniteTimeSpan)
        {
            throw new ArgumentOutOfRangeException(nameof(options), "RequestTimeout must be positive or Timeout.InfiniteTimeSpan.");
        }

        if (options.MaxRetries < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(options), "MaxRetries cannot be negative.");
        }

        if (options.InitialRetryDelay < TimeSpan.Zero || options.MaxRetryDelay < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(options), "Retry delays cannot be negative.");
        }

        _apiKey = options.ApiKey;
        _baseAddress = baseAddress.AbsoluteUri.EndsWith('/') ? baseAddress : new Uri(baseAddress.AbsoluteUri + "/");
        _requestTimeout = options.RequestTimeout;
        _maxRetries = options.MaxRetries;
        _initialRetryDelay = options.InitialRetryDelay;
        _maxRetryDelay = options.MaxRetryDelay;
        _retryJobCreationOnServerError = options.RetryJobCreationOnServerError;
        _time = time;

        if (httpClient is null)
        {
            // No automatic redirects: the API key header must never follow a redirect to another host.
            var handler = new SocketsHttpHandler
            {
                AllowAutoRedirect = false,
                PooledConnectionLifetime = TimeSpan.FromMinutes(5),
            };
            _http = new HttpClient(handler, disposeHandler: true) { Timeout = Timeout.InfiniteTimeSpan };
            _ownsHttpClient = true;
        }
        else
        {
            _http = httpClient;
        }
    }

    /// <summary>The API base address used by this client.</summary>
    public Uri BaseAddress => _baseAddress;

    // ---------------------------------------------------------------- Jobs

    /// <summary>Creates a download job for <paramref name="url"/> with the default options (<c>POST /jobs</c>).</summary>
    /// <param name="url">Video, playlist, channel or show URL. A playlist, channel or show creates a batch.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    public Task<CreateJobResponse> CreateJobAsync(string url, CancellationToken cancellationToken = default) =>
        CreateJobAsync(new CreateJobRequest(url), cancellationToken);

    /// <summary>Creates a download job (<c>POST /jobs</c>).</summary>
    /// <param name="request">The job options.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The job ID, or the batch created for a playlist, channel or show.</returns>
    public Task<CreateJobResponse> CreateJobAsync(CreateJobRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.Url, nameof(request));
        return SendAsync(HttpMethod.Post, "jobs", query: null,
            Serialize(request, TornadoJsonContext.Default.CreateJobRequest),
            RetryClass.CreatesJobs, TornadoJsonContext.Default.CreateJobResponse, cancellationToken);
    }

    /// <summary>Reads the status of a job (<c>GET /jobs/{id}</c>).</summary>
    /// <param name="jobId">The job UUID.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <exception cref="TornadoNotFoundException">The job does not exist for this key.</exception>
    public Task<Job> GetJobAsync(string jobId, CancellationToken cancellationToken = default) =>
        ReadJobAsync(jobId, retryBefore: null, cancellationToken);

    private Task<Job> ReadJobAsync(string jobId, Deadline? retryBefore, CancellationToken cancellationToken)
    {
        var path = "jobs/" + EscapeId(jobId, nameof(jobId));
        return SendAsync(HttpMethod.Get, path, query: null, body: null,
            RetryClass.Safe, TornadoJsonContext.Default.Job, cancellationToken, retryBefore);
    }

    /// <summary>Lists jobs, newest first (<c>GET /jobs</c>).</summary>
    /// <param name="options">Page and status filter; <see langword="null"/> for the API defaults.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    public Task<JobList> ListJobsAsync(ListJobsOptions? options = null, CancellationToken cancellationToken = default)
    {
        var query = new List<string>(3);
        if (options?.Limit is { } limit)
        {
            query.Add("limit=" + limit.ToString(CultureInfo.InvariantCulture));
        }

        if (options?.Offset is { } offset)
        {
            query.Add("offset=" + offset.ToString(CultureInfo.InvariantCulture));
        }

        if (options?.Status is { } status)
        {
            query.Add("status=" + status.ToQueryValue());
        }

        return SendAsync(HttpMethod.Get, "jobs", query.Count == 0 ? null : string.Join('&', query), body: null,
            RetryClass.Safe, TornadoJsonContext.Default.JobList, cancellationToken);
    }

    /// <summary>
    /// Cancels a queued or in-flight job (<c>DELETE /jobs/{id}</c>). An in-flight job stops at its next checkpoint;
    /// poll it for the final status. A job already in a final status gives <see cref="TornadoBadRequestException"/>.
    /// </summary>
    /// <param name="jobId">The job UUID.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    public Task<CancelJobResponse> CancelJobAsync(string jobId, CancellationToken cancellationToken = default)
    {
        var path = "jobs/" + EscapeId(jobId, nameof(jobId));
        return SendAsync(HttpMethod.Delete, path, query: null, body: null,
            RetryClass.Safe, TornadoJsonContext.Default.CancelJobResponse, cancellationToken);
    }

    /// <summary>
    /// Creates a new job from a <c>Failed</c>, <c>Warning</c> or client-<c>Cancelled</c> job with the same options
    /// (<c>POST /jobs/{id}/retry</c>). Cookies of the original job are not reused.
    /// </summary>
    /// <param name="jobId">The UUID of the job to run again.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    public Task<RetryJobResponse> RetryJobAsync(string jobId, CancellationToken cancellationToken = default)
    {
        var path = "jobs/" + EscapeId(jobId, nameof(jobId)) + "/retry";
        return SendAsync(HttpMethod.Post, path, query: null, body: null,
            RetryClass.CreatesJobs, TornadoJsonContext.Default.RetryJobResponse, cancellationToken);
    }

    /// <summary>
    /// Deletes the delivered file, or every file of a multi-clip job, from storage (<c>DELETE /jobs/{id}/file</c>).
    /// The job record is kept.
    /// </summary>
    /// <param name="jobId">The job UUID.</param>
    /// <param name="storage">
    /// For a job created with inline S3-compatible storage: the same storage block, with credentials allowed to delete.
    /// <see langword="null"/> for a job delivered to a saved destination.
    /// </param>
    /// <param name="cancellationToken">Cancels the call.</param>
    public Task<DeleteJobFileResponse> DeleteJobFileAsync(
        string jobId, InlineStorage? storage = null, CancellationToken cancellationToken = default)
    {
        var path = "jobs/" + EscapeId(jobId, nameof(jobId)) + "/file";
        var body = storage is null
            ? null
            : Serialize(new DeleteJobFileBody(storage), TornadoJsonContext.Default.DeleteJobFileBody);
        return SendAsync(HttpMethod.Delete, path, query: null, body,
            RetryClass.Safe, TornadoJsonContext.Default.DeleteJobFileResponse, cancellationToken);
    }

    /// <summary>
    /// Polls <see cref="GetJobAsync"/> until the job reaches a final status, and returns it. A <c>Failed</c>,
    /// <c>Warning</c>, <c>Skipped</c> or cancelled job is returned, not thrown: inspect <see cref="Job.Status"/>.
    /// </summary>
    /// <param name="jobId">The job UUID.</param>
    /// <param name="options">Poll interval and maximum wait (defaults: 3 seconds, 1 hour).</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    /// <exception cref="TornadoWaitTimeoutException">The maximum wait elapsed first. The job keeps running.</exception>
    public async Task<Job> WaitForJobAsync(
        string jobId, WaitOptions? options = null, CancellationToken cancellationToken = default)
    {
        _ = EscapeId(jobId, nameof(jobId));
        var (interval, timeout) = ResolveWait(options, DefaultJobPollInterval, DefaultJobWaitTimeout);
        var start = _time.GetTimestamp();
        while (true)
        {
            var job = await ReadJobAsync(jobId, new Deadline(start, timeout), cancellationToken).ConfigureAwait(false);
            if (job.IsTerminal)
            {
                return job;
            }

            await PauseOrThrowAsync("Job", jobId, job.RawStatus, start, interval, timeout, cancellationToken).ConfigureAwait(false);
        }
    }

    // ---------------------------------------------------------------- Bulk

    /// <summary>
    /// Creates up to 100 jobs sharing the same options in one request (<c>POST /jobs/bulk</c>). Requires a direct API key.
    /// The returned <see cref="BulkJobsResponse.BatchId"/> is not a <c>GET /batch/{id}</c> resource: follow each job.
    /// </summary>
    /// <param name="request">The URLs and shared options.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    public Task<BulkJobsResponse> CreateBulkJobsAsync(CreateBulkJobsRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        return SendAsync(HttpMethod.Post, "jobs/bulk", query: null,
            Serialize(request, TornadoJsonContext.Default.CreateBulkJobsRequest),
            RetryClass.CreatesJobs, TornadoJsonContext.Default.BulkJobsResponse, cancellationToken);
    }

    // ---------------------------------------------------------------- Batches

    /// <summary>Reads the progress of a playlist, channel or Spotify show batch (<c>GET /batch/{id}</c>).</summary>
    /// <param name="batchId">The batch UUID returned by <see cref="CreateJobAsync(CreateJobRequest, CancellationToken)"/>.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    public Task<Batch> GetBatchAsync(string batchId, CancellationToken cancellationToken = default) =>
        ReadBatchAsync(batchId, retryBefore: null, cancellationToken);

    private Task<Batch> ReadBatchAsync(string batchId, Deadline? retryBefore, CancellationToken cancellationToken)
    {
        var path = "batch/" + EscapeId(batchId, nameof(batchId));
        return SendAsync(HttpMethod.Get, path, query: null, body: null,
            RetryClass.Safe, TornadoJsonContext.Default.Batch, cancellationToken, retryBefore);
    }

    /// <summary>
    /// Renames episodes of a paused batch before it starts (<c>PATCH /batch/{id}/jobs</c>). Renames are applied
    /// one by one: a successful response can still list errors.
    /// </summary>
    /// <param name="batchId">The batch UUID.</param>
    /// <param name="renames">The renames.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    public Task<RenameBatchJobsResponse> RenameBatchJobsAsync(
        string batchId, IEnumerable<BatchJobRename> renames, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(renames);
        var path = "batch/" + EscapeId(batchId, nameof(batchId)) + "/jobs";
        var body = Serialize(new RenameBatchJobsBody(renames.ToArray()), TornadoJsonContext.Default.RenameBatchJobsBody);
        return SendAsync(HttpMethod.Patch, path, query: null, body,
            RetryClass.Safe, TornadoJsonContext.Default.RenameBatchJobsResponse, cancellationToken);
    }

    /// <summary>
    /// Starts a paused batch (<c>POST /batch/{id}/start</c>). Calling it again on a partly started batch starts the
    /// remaining children only.
    /// </summary>
    /// <param name="batchId">The batch UUID.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    public Task<StartBatchResponse> StartBatchAsync(string batchId, CancellationToken cancellationToken = default)
    {
        var path = "batch/" + EscapeId(batchId, nameof(batchId)) + "/start";
        return SendAsync(HttpMethod.Post, path, query: null, body: null,
            RetryClass.Safe, TornadoJsonContext.Default.StartBatchResponse, cancellationToken);
    }

    /// <summary>
    /// Polls <see cref="GetBatchAsync"/> until <see cref="Batch.IsFinished"/>, and returns the batch.
    /// A paused batch never finishes until it is started.
    /// </summary>
    /// <param name="batchId">The batch UUID.</param>
    /// <param name="options">Poll interval and maximum wait (defaults: 10 seconds, 6 hours).</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    /// <exception cref="TornadoWaitTimeoutException">The maximum wait elapsed first. The batch keeps running.</exception>
    public async Task<Batch> WaitForBatchAsync(
        string batchId, WaitOptions? options = null, CancellationToken cancellationToken = default)
    {
        _ = EscapeId(batchId, nameof(batchId));
        var (interval, timeout) = ResolveWait(options, DefaultBatchPollInterval, DefaultBatchWaitTimeout);
        var start = _time.GetTimestamp();
        while (true)
        {
            var batch = await ReadBatchAsync(batchId, new Deadline(start, timeout), cancellationToken).ConfigureAwait(false);
            if (batch.IsFinished)
            {
                return batch;
            }

            await PauseOrThrowAsync("Batch", batchId, batch.RawStatus, start, interval, timeout, cancellationToken).ConfigureAwait(false);
        }
    }

    // ---------------------------------------------------------------- Metadata

    /// <summary>Reads video metadata without downloading the video (<c>POST /metadata</c>).</summary>
    /// <param name="url">The video URL.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    public Task<VideoMetadata> GetMetadataAsync(string url, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(url);
        return SendAsync(HttpMethod.Post, "metadata", query: null,
            Serialize(new UrlBody(url), TornadoJsonContext.Default.UrlBody),
            RetryClass.Safe, TornadoJsonContext.Default.VideoMetadata, cancellationToken);
    }

    /// <summary>Tells whether a YouTube URL is a Short, a regular video or a live stream (<c>POST /is-short</c>).</summary>
    /// <param name="url">A YouTube URL.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    public Task<IsShortResult> IsShortAsync(string url, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(url);
        return SendAsync(HttpMethod.Post, "is-short", query: null,
            Serialize(new UrlBody(url), TornadoJsonContext.Default.UrlBody),
            RetryClass.Safe, TornadoJsonContext.Default.IsShortResult, cancellationToken);
    }

    /// <summary>Tells whether a Spotify show has at least one video episode (<c>GET /spotify/show/{id}/hasVideo</c>).</summary>
    /// <param name="showId">The base62 show ID from the show URL.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    public Task<SpotifyShowVideoInfo> GetSpotifyShowHasVideoAsync(string showId, CancellationToken cancellationToken = default)
    {
        var path = "spotify/show/" + EscapeId(showId, nameof(showId)) + "/hasVideo";
        return SendAsync(HttpMethod.Get, path, query: null, body: null,
            RetryClass.Safe, TornadoJsonContext.Default.SpotifyShowVideoInfo, cancellationToken);
    }

    // ---------------------------------------------------------------- Usage

    /// <summary>Reads the usage counters of the API key (<c>GET /usage</c>).</summary>
    /// <param name="cancellationToken">Cancels the call.</param>
    public Task<Usage> GetUsageAsync(CancellationToken cancellationToken = default) =>
        SendAsync(HttpMethod.Get, "usage", query: null, body: null,
            RetryClass.Safe, TornadoJsonContext.Default.Usage, cancellationToken);

    // ---------------------------------------------------------------- Lifetime

    /// <summary>Releases the <see cref="HttpClient"/> if this client created it.</summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0 && _ownsHttpClient)
        {
            _http.Dispose();
        }
    }

    /// <summary>Describes the client without revealing the API key.</summary>
    public override string ToString() => $"TornadoClient {{ BaseAddress = {_baseAddress}, ApiKey = *** }}";

    // ---------------------------------------------------------------- Transport

    /// <summary>How a failure of the call may be retried.</summary>
    private enum RetryClass
    {
        /// <summary>No side effect, or repeating it is harmless: retried on 429, 5xx, timeout and connection error.</summary>
        Safe,

        /// <summary>Creates jobs: retried on 429, on 503 only with Retry-After, unless the option allows more.</summary>
        CreatesJobs,
    }

    /// <summary>End of a wait: no retry starts after it.</summary>
    private readonly record struct Deadline(long Start, TimeSpan Timeout);

    private async Task<T> SendAsync<T>(
        HttpMethod method,
        string path,
        string? query,
        byte[]? body,
        RetryClass retryClass,
        JsonTypeInfo<T> responseType,
        CancellationToken cancellationToken,
        Deadline? retryBefore = null)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        var uri = new Uri(_baseAddress, query is null ? path : path + "?" + query);
        var mayRepeatSideEffects = retryClass == RetryClass.Safe || _retryJobCreationOnServerError;

        for (var attempt = 0; ; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            TornadoException failure;
            TimeSpan? retryAfter = null;
            bool retryable;

            using (var attemptCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
            {
                if (_requestTimeout != Timeout.InfiniteTimeSpan)
                {
                    attemptCts.CancelAfter(_requestTimeout);
                }

                try
                {
                    using var request = CreateRequest(method, uri, body);
                    if (body is null && retryClass == RetryClass.CreatesJobs)
                    {
                        // Without a content, SocketsHttpHandler itself sends the POST again when the connection closes early.
                        request.Content = new ByteArrayContent(Array.Empty<byte>());
                    }

                    using var response = await _http
                        .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, attemptCts.Token)
                        .ConfigureAwait(false);
                    var text = await ReadTextAsync(response.Content, attemptCts.Token).ConfigureAwait(false);

                    if (response.IsSuccessStatusCode)
                    {
                        return Deserialize(text, responseType, (int)response.StatusCode, method, path);
                    }

                    var apiError = ErrorFactory.Create(response, text, _apiKey, _time.UtcNow, method.Method, path);
                    failure = apiError;
                    retryAfter = apiError.RetryAfter;
                    // The API refuses with 503 and Retry-After before creating anything. The gateway in front of it also
                    // sends Retry-After on 500, 502, 504 and 52x, which can follow a created job.
                    retryable = apiError.StatusCode == 429
                        || (apiError.StatusCode >= 500 && mayRepeatSideEffects)
                        || (apiError.StatusCode == 503 && retryAfter is not null);
                }
                catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
                {
                    var limit = attemptCts.IsCancellationRequested ? _requestTimeout.ToString() : "the timeout of the HttpClient";
                    failure = new TornadoRequestTimeoutException(
                        $"Tornado API did not answer {method.Method} /{path} within {limit}.", ex);
                    retryable = mayRepeatSideEffects;
                }
                catch (HttpRequestException ex)
                {
                    failure = new TornadoConnectionException(
                        $"Could not reach Tornado API for {method.Method} /{path}: {ex.Message}", ex);
                    retryable = mayRepeatSideEffects;
                }
            }

            if (!retryable || attempt >= _maxRetries)
            {
                throw failure;
            }

            var delay = ComputeRetryDelay(attempt, retryAfter);
            if (delay is null || (retryBefore is { } end && end.Timeout != Timeout.InfiniteTimeSpan
                && _time.GetElapsedTime(end.Start) + delay.Value > end.Timeout))
            {
                throw failure;
            }

            await _time.Delay(delay.Value, cancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task<string> ReadTextAsync(HttpContent content, CancellationToken cancellationToken)
    {
        try
        {
            return await content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (InvalidOperationException ex) when (ex.InnerException is ArgumentException)
        {
            // Charset unknown to .NET (for example "utf8"): the body is already buffered, and JSON is UTF-8.
            return Encoding.UTF8.GetString(await content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false));
        }
    }

    private HttpRequestMessage CreateRequest(HttpMethod method, Uri uri, byte[]? body)
    {
        var request = new HttpRequestMessage(method, uri);
        request.Headers.TryAddWithoutValidation(ApiKeyHeader, _apiKey);
        request.Headers.TryAddWithoutValidation("User-Agent", UserAgent);
        request.Headers.Accept.Add(AcceptJson);
        if (body is not null)
        {
            var content = new ByteArrayContent(body);
            content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
            request.Content = content;
        }

        return request;
    }

    /// <summary>
    /// Exponential backoff with up to 20 % jitter, capped by <c>MaxRetryDelay</c>. A <c>Retry-After</c> is a minimum;
    /// one longer than <c>MaxRetryDelay</c> stops the retries (null).
    /// </summary>
    internal TimeSpan? ComputeRetryDelay(int attempt, TimeSpan? retryAfter)
    {
        var exponential = _initialRetryDelay.Ticks * Math.Pow(2, Math.Min(attempt, 30));
        var withJitter = exponential * (1 + (0.2 * _time.NextJitter()));
        var backoff = TimeSpan.FromTicks((long)Math.Min(withJitter, _maxRetryDelay.Ticks));
        if (retryAfter is { } advised)
        {
            if (advised > _maxRetryDelay)
            {
                return null;
            }

            return advised > backoff ? advised : backoff;
        }

        return backoff;
    }

    private T Deserialize<T>(string text, JsonTypeInfo<T> type, int status, HttpMethod method, string path)
    {
        try
        {
            var value = JsonSerializer.Deserialize(text, type);
            if (value is not null)
            {
                return value;
            }
        }
        catch (JsonException ex)
        {
            throw new TornadoException(
                $"Tornado API returned HTTP {status} for {method.Method} /{path} with a body that is not the expected JSON.", ex);
        }

        throw new TornadoException($"Tornado API returned HTTP {status} for {method.Method} /{path} with an empty JSON body.");
    }

    private async Task PauseOrThrowAsync(
        string kind, string id, string? lastStatus, long start, TimeSpan interval, TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        var elapsed = _time.GetElapsedTime(start);
        var wait = interval;
        if (timeout != Timeout.InfiniteTimeSpan)
        {
            var remaining = timeout - elapsed;
            if (remaining <= TimeSpan.Zero)
            {
                throw new TornadoWaitTimeoutException(
                    $"{kind} {id} did not reach a final status within {timeout} (last status: {lastStatus ?? "unknown"}).",
                    id, lastStatus, elapsed);
            }

            if (remaining < wait)
            {
                wait = remaining;
            }
        }

        await _time.Delay(wait, cancellationToken).ConfigureAwait(false);
    }

    private static (TimeSpan Interval, TimeSpan Timeout) ResolveWait(
        WaitOptions? options, TimeSpan defaultInterval, TimeSpan defaultTimeout)
    {
        var interval = options?.PollInterval ?? defaultInterval;
        var timeout = options?.Timeout ?? defaultTimeout;
        if (interval <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(options), "PollInterval must be positive.");
        }

        if (timeout <= TimeSpan.Zero && timeout != Timeout.InfiniteTimeSpan)
        {
            throw new ArgumentOutOfRangeException(nameof(options), "Timeout must be positive or Timeout.InfiniteTimeSpan.");
        }

        return (interval, timeout);
    }

    private static byte[] Serialize<T>(T value, JsonTypeInfo<T> type) => JsonSerializer.SerializeToUtf8Bytes(value, type);

    private static string EscapeId(string id, string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id, parameterName);
        if (id is "." or "..")
        {
            // Escaping does not protect these: Uri would resolve them to another route.
            throw new ArgumentException("The identifier is not valid.", parameterName);
        }

        return Uri.EscapeDataString(id);
    }

    private static void ValidateApiKey(string apiKey)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new ArgumentException("An API key is required.", nameof(apiKey));
        }

        foreach (var c in apiKey)
        {
            // Header values cannot hold control or non-ASCII characters. The message never repeats the key.
            if (c < 0x21 || c > 0x7E)
            {
                throw new ArgumentException("The API key contains characters that cannot be sent in an HTTP header.", nameof(apiKey));
            }
        }
    }
}
