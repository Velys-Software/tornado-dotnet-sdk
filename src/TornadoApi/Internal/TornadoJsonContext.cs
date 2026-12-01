using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;
using TornadoApi.Webhooks;

namespace TornadoApi.Internal;

/// <summary>Source-generated serializers: no reflection, trimming and AOT friendly.</summary>
[JsonSourceGenerationOptions(
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    NumberHandling = JsonNumberHandling.AllowReadingFromString)]
[JsonSerializable(typeof(CreateJobRequest))]
[JsonSerializable(typeof(CreateJobResponse))]
[JsonSerializable(typeof(Job))]
[JsonSerializable(typeof(JobList))]
[JsonSerializable(typeof(CancelJobResponse))]
[JsonSerializable(typeof(RetryJobResponse))]
[JsonSerializable(typeof(DeleteJobFileBody))]
[JsonSerializable(typeof(DeleteJobFileResponse))]
[JsonSerializable(typeof(CreateBulkJobsRequest))]
[JsonSerializable(typeof(BulkJobsResponse))]
[JsonSerializable(typeof(Batch))]
[JsonSerializable(typeof(RenameBatchJobsBody))]
[JsonSerializable(typeof(RenameBatchJobsResponse))]
[JsonSerializable(typeof(StartBatchResponse))]
[JsonSerializable(typeof(UrlBody))]
[JsonSerializable(typeof(VideoMetadata))]
[JsonSerializable(typeof(IsShortResult))]
[JsonSerializable(typeof(SpotifyShowVideoInfo))]
[JsonSerializable(typeof(Usage))]
[JsonSerializable(typeof(JobWebhookEvent))]
[JsonSerializable(typeof(OrganizationWebhookEvent))]
internal sealed partial class TornadoJsonContext : JsonSerializerContext
{
}

/// <summary>Body <c>{"url": …}</c> of <c>POST /metadata</c> and <c>POST /is-short</c>.</summary>
internal sealed class UrlBody
{
    public UrlBody(string url)
    {
        Url = url;
    }

    [JsonPropertyName("url")] public string Url { get; }
}

/// <summary>Body <c>{"storage": …}</c> of <c>DELETE /jobs/{id}/file</c>.</summary>
internal sealed class DeleteJobFileBody
{
    public DeleteJobFileBody(InlineStorage storage)
    {
        Storage = storage;
    }

    [JsonPropertyName("storage")] public InlineStorage Storage { get; }
}

/// <summary>Body <c>{"renames": […]}</c> of <c>PATCH /batch/{id}/jobs</c>.</summary>
internal sealed class RenameBatchJobsBody
{
    public RenameBatchJobsBody(IReadOnlyList<BatchJobRename> renames)
    {
        Renames = renames;
    }

    [JsonPropertyName("renames")] public IReadOnlyList<BatchJobRename> Renames { get; }
}

/// <summary>Writes <see cref="StorageProvider"/> as <c>s3</c>, <c>blob</c>, <c>gcs</c> or <c>oss</c>.</summary>
internal sealed class StorageProviderJsonConverter : JsonConverter<StorageProvider>
{
    public override StorageProvider Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.GetString() switch
        {
            "s3" => StorageProvider.S3,
            "blob" => StorageProvider.Blob,
            "gcs" => StorageProvider.Gcs,
            "oss" => StorageProvider.Oss,
            var other => throw new JsonException($"Unknown storage provider '{other}'."),
        };

    public override void Write(Utf8JsonWriter writer, StorageProvider value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value switch
        {
            StorageProvider.S3 => "s3",
            StorageProvider.Blob => "blob",
            StorageProvider.Gcs => "gcs",
            StorageProvider.Oss => "oss",
            _ => throw new JsonException($"Unknown storage provider '{value}'."),
        });
}
