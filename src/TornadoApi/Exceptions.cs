using System;
using System.Text.Json;

namespace TornadoApi;

/// <summary>Base class of every exception thrown by the SDK.</summary>
public class TornadoException : Exception
{
    /// <summary>Creates the exception.</summary>
    public TornadoException(string message) : base(message)
    {
    }

    /// <summary>Creates the exception with the error that caused it.</summary>
    public TornadoException(string message, Exception? innerException) : base(message, innerException)
    {
    }
}

/// <summary>
/// The API answered with a status other than 2xx. Branch on <see cref="StatusCode"/> first, then on
/// <see cref="ErrorCode"/> when the endpoint documents a stable code such as <c>rate_limit_exceeded</c>.
/// </summary>
public class TornadoApiException : TornadoException
{
    /// <summary>Creates the exception.</summary>
    /// <param name="message">Exception message.</param>
    /// <param name="statusCode">HTTP status code.</param>
    /// <param name="errorCode">The <c>error</c> field of the JSON body, if any.</param>
    /// <param name="errorMessage">The <c>message</c> field of the JSON body, if any.</param>
    /// <param name="responseBody">Raw response body (truncated), if any.</param>
    /// <param name="details">The JSON body, when it was a JSON object.</param>
    /// <param name="retryAfter">Wait requested by the API, from <c>Retry-After</c> or <c>retry_after</c>.</param>
    public TornadoApiException(
        string message,
        int statusCode,
        string? errorCode = null,
        string? errorMessage = null,
        string? responseBody = null,
        JsonElement? details = null,
        TimeSpan? retryAfter = null)
        : base(message)
    {
        StatusCode = statusCode;
        ErrorCode = errorCode;
        ErrorMessage = errorMessage;
        ResponseBody = responseBody;
        Details = details;
        RetryAfter = retryAfter;
    }

    /// <summary>HTTP status code returned by the API.</summary>
    public int StatusCode { get; }

    /// <summary>
    /// The <c>error</c> field of the JSON body: a stable code (for example <c>invalid_api_key</c>,
    /// <c>budget_paused</c>) or a sentence, depending on the check that refused the request.
    /// <see langword="null"/> when the body was empty or not JSON.
    /// </summary>
    public string? ErrorCode { get; }

    /// <summary>The <c>message</c> field of the JSON body, when present.</summary>
    public string? ErrorMessage { get; }

    /// <summary>The raw response body (at most 4,096 characters). Some rejections have an empty or plain-text body.</summary>
    public string? ResponseBody { get; }

    /// <summary>
    /// The JSON body when it was an object, for reading extra fields such as <c>billing_url</c>,
    /// <c>limit_requests_per_second</c> or <c>max_playlist_batch_size</c>.
    /// </summary>
    public JsonElement? Details { get; }

    /// <summary>Wait requested by the API through the <c>Retry-After</c> header or the <c>retry_after</c> field.</summary>
    public TimeSpan? RetryAfter { get; }
}

/// <summary>HTTP 400: the request was refused, for example an invalid URL, option or folder name.</summary>
public class TornadoBadRequestException : TornadoApiException
{
    /// <inheritdoc cref="TornadoApiException(string,int,string,string,string,JsonElement?,TimeSpan?)"/>
    public TornadoBadRequestException(string message, int statusCode, string? errorCode = null, string? errorMessage = null,
        string? responseBody = null, JsonElement? details = null, TimeSpan? retryAfter = null)
        : base(message, statusCode, errorCode, errorMessage, responseBody, details, retryAfter)
    {
    }
}

/// <summary>HTTP 401: the API key is missing, unknown or revoked.</summary>
public class TornadoAuthenticationException : TornadoApiException
{
    /// <inheritdoc cref="TornadoApiException(string,int,string,string,string,JsonElement?,TimeSpan?)"/>
    public TornadoAuthenticationException(string message, int statusCode, string? errorCode = null, string? errorMessage = null,
        string? responseBody = null, JsonElement? details = null, TimeSpan? retryAfter = null)
        : base(message, statusCode, errorCode, errorMessage, responseBody, details, retryAfter)
    {
    }
}

/// <summary>
/// HTTP 403: the key cannot perform this request (for example <c>trial_expired</c>, <c>key_paused</c>,
/// <c>budget_paused</c>, <c>subscription_suspended</c>, a storage quota or an IP restriction).
/// </summary>
public class TornadoPermissionDeniedException : TornadoApiException
{
    /// <inheritdoc cref="TornadoApiException(string,int,string,string,string,JsonElement?,TimeSpan?)"/>
    public TornadoPermissionDeniedException(string message, int statusCode, string? errorCode = null, string? errorMessage = null,
        string? responseBody = null, JsonElement? details = null, TimeSpan? retryAfter = null)
        : base(message, statusCode, errorCode, errorMessage, responseBody, details, retryAfter)
    {
    }
}

/// <summary>HTTP 404: the job, batch or show does not exist for this key.</summary>
public class TornadoNotFoundException : TornadoApiException
{
    /// <inheritdoc cref="TornadoApiException(string,int,string,string,string,JsonElement?,TimeSpan?)"/>
    public TornadoNotFoundException(string message, int statusCode, string? errorCode = null, string? errorMessage = null,
        string? responseBody = null, JsonElement? details = null, TimeSpan? retryAfter = null)
        : base(message, statusCode, errorCode, errorMessage, responseBody, details, retryAfter)
    {
    }
}

/// <summary>
/// HTTP 429: request rate, server capacity or an account quota reached. Thrown after the client's own
/// retries are exhausted; <see cref="TornadoApiException.RetryAfter"/> holds the advised wait when known.
/// </summary>
public class TornadoRateLimitException : TornadoApiException
{
    /// <inheritdoc cref="TornadoApiException(string,int,string,string,string,JsonElement?,TimeSpan?)"/>
    public TornadoRateLimitException(string message, int statusCode, string? errorCode = null, string? errorMessage = null,
        string? responseBody = null, JsonElement? details = null, TimeSpan? retryAfter = null)
        : base(message, statusCode, errorCode, errorMessage, responseBody, details, retryAfter)
    {
    }
}

/// <summary>HTTP 5xx: a server, gateway or storage failure. Thrown after the client's own retries are exhausted.</summary>
public class TornadoServerException : TornadoApiException
{
    /// <inheritdoc cref="TornadoApiException(string,int,string,string,string,JsonElement?,TimeSpan?)"/>
    public TornadoServerException(string message, int statusCode, string? errorCode = null, string? errorMessage = null,
        string? responseBody = null, JsonElement? details = null, TimeSpan? retryAfter = null)
        : base(message, statusCode, errorCode, errorMessage, responseBody, details, retryAfter)
    {
    }
}

/// <summary>One HTTP attempt exceeded <see cref="TornadoClientOptions.RequestTimeout"/> (after any retries).</summary>
public class TornadoRequestTimeoutException : TornadoException
{
    /// <summary>Creates the exception.</summary>
    public TornadoRequestTimeoutException(string message, Exception? innerException = null) : base(message, innerException)
    {
    }
}

/// <summary>The API could not be reached: DNS, TCP or TLS failure, or a connection closed early (after any retries).</summary>
public class TornadoConnectionException : TornadoException
{
    /// <summary>Creates the exception.</summary>
    public TornadoConnectionException(string message, Exception? innerException = null) : base(message, innerException)
    {
    }
}

/// <summary>
/// <see cref="TornadoClient.WaitForJobAsync"/> or <see cref="TornadoClient.WaitForBatchAsync"/> reached its
/// timeout before a final status. The job or batch keeps running on the server.
/// <see cref="Exception.InnerException"/> holds the error of the last status request when that request failed.
/// </summary>
public class TornadoWaitTimeoutException : TornadoException
{
    /// <summary>Creates the exception.</summary>
    /// <param name="message">Exception message.</param>
    /// <param name="resourceId">The job or batch ID.</param>
    /// <param name="lastStatus">The last status read.</param>
    /// <param name="elapsed">Time spent waiting.</param>
    public TornadoWaitTimeoutException(string message, string resourceId, string? lastStatus, TimeSpan elapsed)
        : this(message, resourceId, lastStatus, elapsed, innerException: null)
    {
    }

    /// <summary>Creates the exception with the failure of the last status request.</summary>
    /// <param name="message">Exception message.</param>
    /// <param name="resourceId">The job or batch ID.</param>
    /// <param name="lastStatus">The last status read.</param>
    /// <param name="elapsed">Time spent waiting.</param>
    /// <param name="innerException">The error of the last status request, if it failed.</param>
    public TornadoWaitTimeoutException(
        string message, string resourceId, string? lastStatus, TimeSpan elapsed, Exception? innerException)
        : base(message, innerException)
    {
        ResourceId = resourceId;
        LastStatus = lastStatus;
        Elapsed = elapsed;
    }

    /// <summary>The job or batch ID that was polled.</summary>
    public string ResourceId { get; }

    /// <summary>
    /// The last status returned by the API, as sent (for example <c>Processing</c>), or <see langword="null"/> when no
    /// status request succeeded.
    /// </summary>
    public string? LastStatus { get; }

    /// <summary>Time spent waiting.</summary>
    public TimeSpan Elapsed { get; }
}
