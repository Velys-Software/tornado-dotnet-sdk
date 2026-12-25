# Tornado .NET SDK reference

Describes version 0.1.0 of the SDK.

This page lists the main types and methods of the SDK. For a guided introduction, read the [README](README.md). For the meaning of every API field, read the [API documentation](https://docs.tornadoapi.io).

## Contents

- [Installation](#installation)
- [Client and options](#client-and-options)
- [Methods](#methods)
- [Job options](#job-options)
- [Job fields](#job-fields)
- [Waiting for completion](#waiting-for-completion)
- [Bulk requests and batches](#bulk-requests-and-batches)
- [Errors](#errors)
- [Retries and timeouts](#retries-and-timeouts)
- [Webhooks](#webhooks)
- [Examples](#examples)
- [Development and tests](#development-and-tests)
- [Publishing](#publishing)

## Installation

```bash
git clone --branch v0.1.0 https://github.com/Velys-Software/tornado-dotnet-sdk.git
dotnet add YourApp.csproj reference tornado-dotnet-sdk/src/TornadoApi/TornadoApi.csproj
```

- Namespace `TornadoApi`, version 0.1.0, target `net8.0`.
- No package dependency. The [README](README.md#installation) explains how to build a local package instead.

## Client and options

```csharp
using TornadoApi;

using var tornado = new TornadoClient(Environment.GetEnvironmentVariable("TORNADO_API_KEY")!);

using var custom = new TornadoClient(new TornadoClientOptions
{
    ApiKey = Environment.GetEnvironmentVariable("TORNADO_API_KEY")!,
    MaxRetries = 5,
});
```

| `TornadoClientOptions` property | Default | Meaning |
|---|---|---|
| `ApiKey` | required | API key, sent in the `x-api-key` header |
| `BaseAddress` | `https://api.tornadoapi.io/` | API base address |
| `RequestTimeout` | 30 seconds | Timeout of one HTTP attempt; `Timeout.InfiniteTimeSpan` disables it |
| `MaxRetries` | 3 | Extra attempts after the first one |
| `InitialRetryDelay` | 1 second | First wait |
| `MaxRetryDelay` | 60 seconds | Longest wait |
| `RetryJobCreationOnServerError` | `false` | Also retry creation calls after an ambiguous failure |

The options are copied when the client is created. A second constructor argument accepts your own `HttpClient`; configure it not to follow redirects. Its own `Timeout` (100 seconds by default in .NET) also applies. The client is disposable. `ToString()` never shows the key. The SDK reads no environment variable by itself.

## Methods

Every method takes an optional `CancellationToken` last and returns a `Task`.

| Method | Route | Result |
|---|---|---|
| `CreateJobAsync(string url)`, `CreateJobAsync(CreateJobRequest)` | `POST /jobs` | `CreateJobResponse` |
| `GetJobAsync(string jobId)` | `GET /jobs/{id}` | `Job` |
| `ListJobsAsync(ListJobsOptions?)` | `GET /jobs` | `JobList` |
| `CancelJobAsync(string jobId)` | `DELETE /jobs/{id}` | `CancelJobResponse` |
| `RetryJobAsync(string jobId)` | `POST /jobs/{id}/retry` | `RetryJobResponse` |
| `DeleteJobFileAsync(string jobId, InlineStorage?)` | `DELETE /jobs/{id}/file` | `DeleteJobFileResponse` |
| `WaitForJobAsync(string jobId, WaitOptions?)` | polls `GET /jobs/{id}` | `Job` |
| `CreateBulkJobsAsync(CreateBulkJobsRequest)` | `POST /jobs/bulk` | `BulkJobsResponse` |
| `GetBatchAsync(string batchId)` | `GET /batch/{id}` | `Batch` |
| `RenameBatchJobsAsync(string batchId, IEnumerable<BatchJobRename>)` | `PATCH /batch/{id}/jobs` | `RenameBatchJobsResponse` |
| `StartBatchAsync(string batchId)` | `POST /batch/{id}/start` | `StartBatchResponse` |
| `WaitForBatchAsync(string batchId, WaitOptions?)` | polls `GET /batch/{id}` | `Batch` |
| `GetMetadataAsync(string url)` | `POST /metadata` | `VideoMetadata` |
| `IsShortAsync(string url)` | `POST /is-short` | `IsShortResult` |
| `GetSpotifyShowHasVideoAsync(string showId)` | `GET /spotify/show/{id}/hasVideo` | `SpotifyShowVideoInfo` |
| `GetUsageAsync()` | `GET /usage` | `Usage` |

`ListJobsOptions` has `Limit`, `Offset` and `Status`. `CreateJobResponse.IsBatch` tells whether the URL created a batch, and `JobIds` lists every job in both cases. Most response classes keep unknown fields in `AdditionalProperties`; `JobList` and `ClipFile` do not.

The SDK does not manage account settings (saved destinations, notifications); use the dashboard.

## Job options

Set these properties in the initializer of `CreateJobRequest(url)` or `CreateBulkJobsRequest(items)`.

| Option | API field | Bulk | Meaning |
|---|---|---|---|
| `Format` | `format` | yes | Output container: `mp4`, `mkv`, `webm`, `mov`, `m4a`, `mp3`, `ogg`, `opus` |
| `VideoCodec` | `video_codec` | yes | `copy`, `h264`, `h265`, `hevc`, `vp9`, `vp8` |
| `AudioCodec` | `audio_codec` | yes | `copy`, `aac`, `opus`, `mp3`, `vorbis` |
| `AudioBitrate` | `audio_bitrate` | yes | Audio bitrate, for example `192k` |
| `VideoQuality` | `video_quality` | yes | CRF value, 0 to 51 (lower is better); used only when the video codec is not `copy` |
| `QualityPreset` | `quality_preset` | yes | `highest`, `high`, `medium`, `low`, `lowest` |
| `MaxResolution` | `max_resolution` | yes | `best`, `2160`, `1440`, `1080`, `720`, `480`, `360`, `240`, `144`, `lowest` |
| `Filename` | `filename` | per item | Output file name; for bulk, set it on each item |
| `Folder` | `folder` | yes | Folder prefix of the delivered file |
| `AudioOnly` | `audio_only` | yes | Deliver audio only; set the format explicitly |
| `DownloadSubtitles` | `download_subtitles` | yes | Also deliver subtitles |
| `DownloadThumbnail` | `download_thumbnail` | yes | Also deliver the thumbnail. Do not rely on it for YouTube: the job can complete without one |
| `ClipStart` | `clip_start` | yes | Start of a single clip, for example `00:01:30` |
| `ClipEnd` | `clip_end` | yes | End of a single clip |
| `Clips` | `clips` | no | Several clips (1 to 100) from one source; cannot be combined with the single clip fields |
| `LiveRecording` | `live_recording` | yes | Record a live stream |
| `LiveFromStart` | `live_from_start` | yes | Record the live stream from its beginning |
| `MaxDuration` | `max_duration` | yes | Maximum recording time of a live stream, in seconds. On-demand videos are delivered, and billed, in full |
| `WaitForVideo` | `wait_for_video` | yes | Wait for a scheduled stream |
| `WebhookUrl` | `webhook_url` | yes | URL that receives the job notifications |
| `EnableProgressWebhook` | `enable_progress_webhook` | no | Also send `progress` notifications |
| `Storage` | `storage` | no | Destination credentials for this job only |
| `StorageProvider` | `storage_provider` | no | Use a destination saved on your account; exclusive with inline storage |
| `Paused` | `paused` | no | Create a Spotify show batch without starting it |
| `Cookies` | `cookies` | no | Cookies used for this job, treated as a secret |

`Clips` is a list of `new ClipRange(clipStart, clipEnd)`. `StorageProvider` is an enum: `S3`, `Blob`, `Gcs`, `Oss`. `Storage` takes one of these objects:

- `new S3Storage(endpoint, bucket, region, accessKey, secretKey)`
- `new AzureBlobStorage(accountName, container) { AccountKey = ... }`, or `SasToken`
- `new GcsStorage(projectId, bucket, serviceAccountJson)`
- `new OssStorage(endpoint, bucket, accessKeyId, accessKeySecret)`

Each has the optional properties `FolderPrefix` and `BaseFolder`.

## Job fields

The main properties of `Job` are:

| Field | Meaning |
|---|---|
| `Id` | Job ID |
| `Status` | Current status, see [Waiting for completion](#waiting-for-completion) |
| `Step` | Processing step while the job runs |
| `S3Url` | Delivery URL of the main file; use it unchanged, query string included. Filled by `GetJobAsync` and `WaitForJobAsync`, empty in `ListJobsAsync` |
| `S3Key` | Storage key of the main file. Filled by `ListJobsAsync` only, empty after `GetJobAsync` and `WaitForJobAsync` |
| `SubtitleUrl` | Delivery URL of the subtitles |
| `ThumbnailUrl` | Delivery URL of the thumbnail |
| `ClipFiles` | One entry per clip, in request order |
| `FileSize` | Size of the delivered file, in bytes |
| `Error` | Human-readable reason; the text can change |
| `ErrorType` | `error` or `warning` |
| `FailureKind` | Stable reason code, for example `private` or `geo_blocked` |
| `Failure` | Details of the typed failure |
| `Title` | Title of the source |
| `BatchId` | Parent batch, if any |
| `RequestedQuality` | Quality requested |
| `ActualQuality` | Quality delivered |
| `CreatedAt` | Creation time (`DateTimeOffset`) |
| `FinishedAt` | End time (`DateTimeOffset`) |
| `WebhookStatus` | State of the notification delivery |

`RawStatus` holds the text of the status, and `IsTerminal` tests it. `Job` also carries timing measurements and the options sent at creation.

## Waiting for completion

`WaitForJobAsync` and `WaitForBatchAsync` poll until a final status, then return the object, whatever that status is. A failed job is not an exception: check `Status`.

| Status | Final | Meaning |
|---|---|---|
| `Pending` | no | Queued |
| `Processing` | no | In progress |
| `Completed` | yes | The file was delivered |
| `Failed` | yes | Technical failure, destination refusal or account refusal |
| `Warning` | yes | The content cannot be delivered (private, geo-blocked, and so on) |
| `Skipped` | yes | The job was skipped |
| `Cancelled` | yes | Cancelled through the API |
| `CancelledByAdmin` | yes | Cancelled by Tornado |

| `WaitOptions` property | Job | Batch |
|---|---|---|
| `PollInterval` | 3 seconds | 10 seconds |
| `Timeout` | 1 hour | 6 hours |

Use `Timeout.InfiniteTimeSpan` to wait without a limit. When the time is over, `TornadoWaitTimeoutException` is thrown, with `ResourceId`, `LastStatus` and `Elapsed`. It does not hold the last object: read it again if you need it.

## Bulk requests and batches

A bulk request and a batch are different things:

- A **bulk request** submits 1 to 100 URLs that share the same options. Its `batch_id` groups the jobs, but it cannot be read with `GET /batch/{id}`: follow each returned job ID. The API can accept only part of the list: compare the returned total with the number of URLs you sent. `rejected_jobs` in the response then gives the refused positions, from 0. Read it in `AdditionalProperties`.
- A **batch** is created by the API when the URL of a job is a playlist, a channel or a Spotify show. It has its own status and counters. A video link that also names a playlist (`watch?v=…&list=PL…`) counts as a playlist: every video is downloaded, and each one is billed.

| Batch status | Meaning |
|---|---|
| `paused` | Created with the paused option, not started |
| `processing` | Children are running |
| `completed` | Every child succeeded |
| `finished` | Every child is done, some failed or were skipped |

`CreateBulkJobsRequest` takes URL strings, or `new BulkJobItem(url) { Filename = ... }` objects.

`Batch.IsFinished` is the test used by `WaitForBatchAsync`. `DoneEpisodes` is the sum of completed, failed and skipped episodes. `RenameBatchJobsAsync` takes `new BatchJobRename(jobId, filename)` values and works on a paused batch only.

## Errors

| Exception | Raised for |
|---|---|
| `TornadoException` | Base class |
| `TornadoApiException` | HTTP error, base of the six classes below; used directly for other codes, such as 409 |
| `TornadoBadRequestException` | 400 |
| `TornadoAuthenticationException` | 401 |
| `TornadoPermissionDeniedException` | 403 |
| `TornadoNotFoundException` | 404 |
| `TornadoRateLimitException` | 429 |
| `TornadoServerException` | 5xx |
| `TornadoRequestTimeoutException` | An attempt timed out |
| `TornadoConnectionException` | No HTTP response |
| `TornadoWaitTimeoutException` | A wait reached its limit |

`TornadoApiException` has `StatusCode`, `ErrorCode`, `ErrorMessage`, `ResponseBody` (up to 4096 characters), `Details` and `RetryAfter`. Cancelling the token raises the standard `OperationCanceledException`.

Branch on the status and on the failure kind, not on the text of the error.

## Retries and timeouts

| Situation | Reads and repeatable calls | `CreateJobAsync`, `CreateBulkJobsAsync`, `RetryJobAsync` |
|---|---|---|
| 429 | retried | retried |
| 5xx | retried | retried only when the API sends `Retry-After`, or when the option is on |
| Network error or timeout | retried | not retried, unless the option is on |

The option is `RetryJobCreationOnServerError`. Turning it on can create a job twice.

This table describes the retries made by the SDK. When a connection drops, .NET can also send a request without a body again by itself, in addition to `MaxRetries`. In version 0.1.0 this includes `RetryJobAsync`: one call can reach the API several times and create several billed jobs. After a network error on `RetryJobAsync`, look at `ListJobsAsync`.

The wait doubles at each attempt, with up to 20% of random jitter. `Retry-After` is a minimum. When it is longer than `MaxRetryDelay`, the exception is thrown at once.

The internal HTTP client does not follow redirects.

**Before you submit again after an error:** an error without a response does not prove that nothing was created. The API can keep creating jobs, for example for a long channel, after the client gave up. Look at `ListJobsAsync` first, because a second submission is downloaded and billed too.

The end of a wait does not stop the job: it continues on the server. [Cancelling a job](https://docs.tornadoapi.io/api-reference/jobs/cancel) while it downloads is billed for the data already downloaded.

## Webhooks

Tornado has two families of notifications. Endpoints created for an organization in the dashboard use one of two modes, chosen there: a shared key in the `X-Tornado-Webhook-Key` header, or an HMAC signature in `X-Tornado-Signature`. In signature mode the shared key is not sent, so check the mode of your endpoint first. Notifications sent to the `webhook_url` of a job can carry an `X-Tornado-Signature` header of the form `t=<unix-seconds>,v1=<hex-hmac>` when signing is enabled for your key.

| Family | Event | Sent when |
|---|---|---|
| Job (`type`) | `job_processing` | The job started |
| Job | `job_completed` | The file was delivered |
| Job | `job_failed` | The job ended as `Failed` |
| Job | `job_warning` | The job ended as `Warning` |
| Job | `job_skipped` | The job ended as `Skipped` |
| Job | `progress` | The stage changed, only with the progress option |
| Job | `batch_completed` | Every child of a batch is done |
| Organization (`event`) | `job.completed` | A job completed |
| Organization | `job.failed` | A job failed or ended with a warning |

Helpers are in the namespace `TornadoApi.Webhooks`:

| Member of `TornadoWebhooks` | Role |
|---|---|
| `VerifyKey(receivedKey, expectedKey)` | Compares the shared key in constant time; returns a boolean |
| `TryParseSignatureHeader(value, out signature)` | Parses the signature header into a `WebhookSignatureHeader` |
| `ParseJobEvent(json)` | Decodes a job event (`JobWebhookEvent`) |
| `ParseOrganizationEvent(json)` | Decodes an organization event (`OrganizationWebhookEvent`) |
| `KeyHeaderName`, `SignatureHeaderName` | Header names |

`WebhookSignatureHeader` has `Timestamp`, `TimestampUtc`, `V1Signatures` and `IsTimestampWithin(tolerance)`. The classes `JobWebhookEventTypes` and `OrganizationWebhookEventTypes` hold the event names.

The SDK parses the signature header but does not compute the HMAC. Compute it on the raw body as described by the signing contract of your key.

Deliveries can be repeated. Deduplicate job events by event type and job ID (batch ID for `batch_completed`), and organization events by `delivery_id`. Answer with a 2xx status quickly and do long work in the background.

## Examples

Create a job and wait for it:

```csharp
using TornadoApi;

using var tornado = new TornadoClient(Environment.GetEnvironmentVariable("TORNADO_API_KEY")!);
var created = await tornado.CreateJobAsync(new CreateJobRequest("https://www.youtube.com/watch?v=VIDEO_ID")
{
    Format = "mp4",
    MaxResolution = "1080",
});

if (!created.IsBatch)
{
    var job = await tornado.WaitForJobAsync(
        created.JobId!, new WaitOptions { Timeout = TimeSpan.FromMinutes(15) });
    Console.WriteLine(job.Status == JobStatus.Completed ? job.S3Url : $"{job.RawStatus}: {job.Error}");
}
```

Submit several URLs:

```csharp
var bulk = await tornado.CreateBulkJobsAsync(new CreateBulkJobsRequest(new[]
{
    new BulkJobItem("https://www.youtube.com/watch?v=VIDEO_ID"),
    new BulkJobItem("https://www.youtube.com/watch?v=VIDEO_ID_2") { Filename = "second" },
})
{
    Folder = "my-folder",
});
Console.WriteLine(string.Join(", ", bulk.JobIds));
if (bulk.TotalJobs < 2)
{
    Console.Error.WriteLine("Some URLs were refused");
}
```

Verify an organization webhook (endpoint in shared key mode):

```csharp
using TornadoApi.Webhooks;

static int Handle(string? receivedKey, string rawBody)
{
    var expected = Environment.GetEnvironmentVariable("TORNADO_WEBHOOK_KEY");
    if (!TornadoWebhooks.VerifyKey(receivedKey, expected))
    {
        return 401;
    }
    var organizationEvent = TornadoWebhooks.ParseOrganizationEvent(rawBody);
    if (organizationEvent.Event == OrganizationWebhookEventTypes.JobCompleted)
    {
        Console.WriteLine(organizationEvent.JobId);
    }
    return 200;
}
```

## Development and tests

```bash
dotnet test
```

The solution is `TornadoApi.sln`; tests use xUnit, simulated responses and a local server. They never call the real API.

| Path under `src/TornadoApi/` | Content |
|---|---|
| `TornadoClient.cs` | Methods, transport, retries, waits |
| `TornadoClientOptions.cs`, `WaitOptions.cs` | Settings |
| `Models/` | Requests and responses |
| `Exceptions.cs` | Exceptions |
| `Webhooks/` | Webhook helpers and events |
| `Internal/TornadoJsonContext.cs` | Generated JSON serialization; register new models here |

## Publishing

The current distribution is the Git tag `v0.1.0`; the README announces a registry package for later. Change the version in `src/TornadoApi/TornadoApi.csproj` and the constant `TornadoClient.SdkVersion`, run the tests, then create the tag. `dotnet pack` builds the package `TornadoApi`. The repository contains no release automation.
