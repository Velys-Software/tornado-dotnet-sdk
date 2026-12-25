# Tornado API .NET SDK

Official .NET client for [Tornado API](https://tornadoapi.io/youtube-downloader-api): send a YouTube or Spotify URL, and the video or audio file is delivered to your own storage (S3-compatible, Azure Blob, Google Cloud Storage, Alibaba OSS).

- Full API documentation: https://docs.tornadoapi.io
- Product page: https://tornadoapi.io/youtube-downloader-api

The package targets .NET 8, uses only the base class library (`HttpClient`, `System.Text.Json` with source generation) and has no runtime dependencies. Every API call is asynchronous and accepts a `CancellationToken`.

## Installation

Install from source. Clone the repository next to your project, then reference the SDK project:

```bash
git clone --branch v0.1.0 https://github.com/Velys-Software/tornado-dotnet-sdk.git
dotnet add YourApp.csproj reference tornado-dotnet-sdk/src/TornadoApi/TornadoApi.csproj
```

To use a package instead of a project reference, build one into a local folder and add that folder as a package source:

```bash
dotnet pack tornado-dotnet-sdk/src/TornadoApi/TornadoApi.csproj -c Release -o ./local-packages
dotnet nuget add source "$PWD/local-packages" --name tornado-local
dotnet add YourApp.csproj package TornadoApi --version 0.1.0
```

Registry package coming soon.

## Quick start

```csharp
using TornadoApi;

using var tornado = new TornadoClient(Environment.GetEnvironmentVariable("TORNADO_API_KEY")!);

var created = await tornado.CreateJobAsync(new CreateJobRequest("https://www.youtube.com/watch?v=VIDEO_ID")
{
    Format = "mp4",
    MaxResolution = "1080",
});

var job = await tornado.WaitForJobAsync(created.JobId!);
Console.WriteLine(job.Status == JobStatus.Completed ? job.S3Url : $"{job.Status}: {job.Error}");
```

Create one `TornadoClient` and reuse it: it is thread-safe and keeps its connections open.

## Waiting for a job

`WaitForJobAsync` polls `GET /jobs/{id}` until the job reaches a final status (`Completed`, `Failed`, `Warning`, `Skipped`, `Cancelled`, `CancelledByAdmin`) and returns it. An unsuccessful job is returned, not thrown: branch on `Status`, then on `FailureKind`, which is stable, rather than on the text of `Error`.

```csharp
try
{
    var job = await tornado.WaitForJobAsync(jobId, new WaitOptions
    {
        PollInterval = TimeSpan.FromSeconds(5),   // default: 3 seconds
        Timeout = TimeSpan.FromMinutes(30),       // default: 1 hour
    }, cancellationToken);

    switch (job.Status)
    {
        case JobStatus.Completed:
            Console.WriteLine($"Delivered: {job.S3Url}");   // signed URL: use it unchanged, it expires
            break;
        case JobStatus.Warning when job.FailureKind == "live_upcoming":
            Console.WriteLine($"Scheduled live, starts at {job.Failure?.ScheduledStartUnix}");
            break;
        case JobStatus.Failed or JobStatus.Warning:
            Console.WriteLine($"{job.FailureKind ?? "unclassified"}: {job.Error}");
            break;
        default:
            Console.WriteLine($"Ended as {job.RawStatus}");
            break;
    }
}
catch (TornadoWaitTimeoutException e)
{
    Console.WriteLine($"Still {e.LastStatus} after {e.Elapsed}. The job keeps running on the server.");
}
```

You can also skip polling and receive a notification: set `WebhookUrl` on the request (see [Webhooks](#webhooks)).

## Playlists, channels and Spotify shows

A URL with a genuine YouTube playlist ID (`list=PL…`, `UU…`, `OL…`), a YouTube channel URL or a Spotify show URL creates a **batch** of jobs, not one job. Check `IsBatch`:

```csharp
var created = await tornado.CreateJobAsync("https://open.spotify.com/show/7iQXmUT7XGuZSzAMjoNWlX");
if (created.IsBatch)
{
    Console.WriteLine($"Batch {created.BatchId}: {created.JobIds.Count} jobs");
    var batch = await tornado.WaitForBatchAsync(created.BatchId!);
    Console.WriteLine($"{batch.CompletedEpisodes} completed, {batch.FailedEpisodes} failed, {batch.SkippedEpisodes} skipped");
}
```

For a Spotify show created with `Paused = true`, rename episodes with `RenameBatchJobsAsync`, then call `StartBatchAsync`.

## Several URLs at once

`CreateBulkJobsAsync` sends up to 100 URLs that share the same options in one request (direct API keys only):

```csharp
var bulk = await tornado.CreateBulkJobsAsync(new CreateBulkJobsRequest(new[]
{
    new BulkJobItem("https://www.youtube.com/watch?v=video1") { Filename = "first" },
    new BulkJobItem("https://www.youtube.com/watch?v=video2"),
})
{
    Folder = "my-downloads",
    Format = "mp4",
});

foreach (var id in bulk.JobIds)
{
    var job = await tornado.WaitForJobAsync(id);
}
```

The `BatchId` of a bulk response only groups the jobs; it is not a `GET /batch/{id}` resource.

## Other calls

| Method | Endpoint |
|---|---|
| `GetJobAsync(id)` | `GET /jobs/{id}` |
| `ListJobsAsync(new ListJobsOptions { Limit, Offset, Status })` | `GET /jobs` |
| `CancelJobAsync(id)` | `DELETE /jobs/{id}` |
| `RetryJobAsync(id)` | `POST /jobs/{id}/retry` |
| `DeleteJobFileAsync(id, storage?)` | `DELETE /jobs/{id}/file` |
| `GetBatchAsync(id)`, `RenameBatchJobsAsync`, `StartBatchAsync` | `/batch/{id}…` |
| `GetMetadataAsync(url)` | `POST /metadata` |
| `IsShortAsync(url)` | `POST /is-short` |
| `GetSpotifyShowHasVideoAsync(showId)` | `GET /spotify/show/{id}/hasVideo` |
| `GetUsageAsync()` | `GET /usage` |

Per-job storage: set `Storage = new S3Storage(...)`, `AzureBlobStorage`, `GcsStorage` or `OssStorage` on the request, or pick a saved destination with `StorageProvider = StorageProvider.Gcs`.

## Webhooks

`TornadoApi.Webhooks.TornadoWebhooks` checks and reads the notifications sent to your server. Read the raw body before parsing it.

Organization endpoints created in the dashboard with **Simple key** verification send the key in `X-Tornado-Webhook-Key`. ASP.NET Core minimal API example:

```csharp
using TornadoApi.Webhooks;

app.MapPost("/webhooks/tornado", async (HttpRequest request) =>
{
    var received = request.Headers[TornadoWebhooks.KeyHeaderName].FirstOrDefault();
    if (!TornadoWebhooks.VerifyKey(received, builder.Configuration["TORNADO_WEBHOOK_KEY"]))
    {
        return Results.Unauthorized();
    }

    using var reader = new StreamReader(request.Body);
    var evt = TornadoWebhooks.ParseOrganizationEvent(await reader.ReadToEndAsync());
    // Deduplicate on evt.DeliveryId before acting. Job fields are in evt.Data (evt.JobId is a shortcut).
    return Results.Ok();
});
```

A `WebhookUrl` set on a job receives per-job events (`job_processing`, `job_completed`, `job_failed`, `job_warning`, `job_skipped`, `batch_completed`, `progress`):

```csharp
app.MapPost("/webhooks/tornado/jobs", async (HttpRequest request) =>
{
    using var reader = new StreamReader(request.Body);
    var evt = TornadoWebhooks.ParseJobEvent(await reader.ReadToEndAsync());

    switch (evt.Type)
    {
        case JobWebhookEventTypes.JobCompleted:
            Console.WriteLine($"{evt.JobId} delivered to {evt.Key}");
            break;
        case JobWebhookEventTypes.JobFailed or JobWebhookEventTypes.JobWarning:
            Console.WriteLine($"{evt.JobId}: {evt.FailureKind ?? "unclassified"} {evt.Error}");
            break;
        case JobWebhookEventTypes.JobSkipped:
            Console.WriteLine($"{evt.JobId} skipped: {evt.Reason}");
            break;
    }

    return Results.Ok(); // answer quickly; deduplicate on (evt.Type, evt.JobId)
});
```

When signing is enabled for your key, per-job notifications carry `X-Tornado-Signature: t=<unix-seconds>,v1=<hex-hmac>`. `TornadoWebhooks.TryParseSignatureHeader` reads it and `IsTimestampWithin(tolerance)` enforces your replay window. The public documentation does not yet describe how the HMAC itself is computed, so this version of the SDK does not verify the `v1` value; never treat a missing signature as verified.

## Errors

Every exception derives from `TornadoException`. Responses other than 2xx throw `TornadoApiException` with `StatusCode`, `ErrorCode` (the `error` field), `ErrorMessage` (the `message` field), `RetryAfter` and `Details` (the JSON body, for fields such as `billing_url`):

| Status | Exception |
|---|---|
| 400 | `TornadoBadRequestException` |
| 401 | `TornadoAuthenticationException` |
| 403 | `TornadoPermissionDeniedException` (`trial_expired`, `key_paused`, `budget_paused`, `subscription_suspended`, quota…) |
| 404 | `TornadoNotFoundException` |
| 429 | `TornadoRateLimitException` |
| 5xx | `TornadoServerException` |
| other | `TornadoApiException` |

`TornadoRequestTimeoutException`, `TornadoConnectionException` and `TornadoWaitTimeoutException` cover timeouts, network failures and the wait helpers. Cancelling your `CancellationToken` throws the usual `OperationCanceledException`.

```csharp
try
{
    await tornado.CreateJobAsync(url);
}
catch (TornadoPermissionDeniedException e) when (e.ErrorCode == "budget_paused")
{
    Console.WriteLine(e.Details?.GetProperty("billing_url").GetString());
}
```

## Retries and timeouts

```csharp
using var tornado = new TornadoClient(new TornadoClientOptions
{
    ApiKey = apiKey,
    RequestTimeout = TimeSpan.FromSeconds(30),     // per HTTP attempt
    MaxRetries = 3,                                // extra attempts after a retryable failure
    InitialRetryDelay = TimeSpan.FromSeconds(1),   // doubles at each retry, with jitter
    MaxRetryDelay = TimeSpan.FromSeconds(60),
});
```

- 429 responses are retried with growing waits. `Retry-After` (header or `retry_after` field) is honoured as a minimum; when it exceeds `MaxRetryDelay`, the error is thrown at once with `RetryAfter` set.
- 5xx responses, timeouts and connection errors are retried for reads and for calls that are safe to repeat.
- Calls that create jobs (`CreateJobAsync`, `CreateBulkJobsAsync`, `RetryJobAsync`) are retried on 429 and on a 503 that carries `Retry-After`, but not on other 5xx, timeouts or connection errors: the API documents that such a failure can follow a job that was already created. List your jobs before submitting again, or set `RetryJobCreationOnServerError = true` to retry anyway.

To use `IHttpClientFactory` or your own handlers, pass an `HttpClient` to `new TornadoClient(options, httpClient)`. The SDK adds its headers to each request and never changes the client's default headers.

## Security

- The API key is sent only in the `x-api-key` header. It never appears in exception messages or in `ToString()`, and the SDK writes no logs.
- The `HttpClient` created by the SDK does not follow redirects, so the key cannot be forwarded to another host. If you pass your own `HttpClient`, set `AllowAutoRedirect = false` on its handler: .NET sends `x-api-key` again to the target of a redirect.
- Cookies sent for age-restricted videos (`CreateJobRequest.Cookies`) give access to a Google account: use a dedicated account.

## Content and rights

Only submit content you own, have licensed, or are otherwise authorized to use. A public URL does not grant the right to copy or reuse its content. Use of the API is subject to the [Terms of Service](https://tornadoapi.io/terms) and the [Acceptable Use Policy](https://tornadoapi.io/acceptable-use). Rights holders can report content at [tornadoapi.io/notice-and-takedown](https://tornadoapi.io/notice-and-takedown).

## License

MIT. See [LICENSE](LICENSE).
