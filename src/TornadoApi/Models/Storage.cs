using System.Text.Json.Serialization;
using TornadoApi.Internal;

namespace TornadoApi;

/// <summary>Provider of a saved storage destination (<c>storage_provider</c> of <c>POST /jobs</c>).</summary>
[JsonConverter(typeof(StorageProviderJsonConverter))]
public enum StorageProvider
{
    /// <summary>S3-compatible storage: <c>"s3"</c>.</summary>
    S3,

    /// <summary>Azure Blob Storage: <c>"blob"</c>.</summary>
    Blob,

    /// <summary>Google Cloud Storage: <c>"gcs"</c>.</summary>
    Gcs,

    /// <summary>Alibaba Cloud OSS: <c>"oss"</c>.</summary>
    Oss,
}

/// <summary>
/// Inline storage credentials sent with one job (<see cref="CreateJobRequest.Storage"/>) or with
/// <see cref="TornadoClient.DeleteJobFileAsync"/>. Serialized with a <c>provider</c> field.
/// Use <see cref="S3Storage"/>, <see cref="AzureBlobStorage"/>, <see cref="GcsStorage"/> or <see cref="OssStorage"/>.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "provider")]
[JsonDerivedType(typeof(S3Storage), "s3")]
[JsonDerivedType(typeof(AzureBlobStorage), "blob")]
[JsonDerivedType(typeof(GcsStorage), "gcs")]
[JsonDerivedType(typeof(OssStorage), "oss")]
public abstract class InlineStorage
{
    private protected InlineStorage()
    {
    }

    /// <summary>Optional folder prefix (for example <c>downloads/2024/</c>).</summary>
    [JsonPropertyName("folder_prefix")] public string? FolderPrefix { get; init; }

    /// <summary>Optional top-level folder (the API default is <c>videos</c>).</summary>
    [JsonPropertyName("base_folder")] public string? BaseFolder { get; init; }
}

/// <summary>S3-compatible storage (AWS S3, Cloudflare R2, MinIO…): <c>provider: "s3"</c>.</summary>
public sealed class S3Storage : InlineStorage
{
    /// <summary>Creates S3 credentials.</summary>
    /// <param name="endpoint">Endpoint URL, for example <c>https://s3.us-east-1.amazonaws.com</c>.</param>
    /// <param name="bucket">Bucket name.</param>
    /// <param name="region">Region, or <c>auto</c> for R2.</param>
    /// <param name="accessKey">Access key ID.</param>
    /// <param name="secretKey">Secret access key.</param>
    public S3Storage(string endpoint, string bucket, string region, string accessKey, string secretKey)
    {
        Endpoint = endpoint;
        Bucket = bucket;
        Region = region;
        AccessKey = accessKey;
        SecretKey = secretKey;
    }

    /// <summary>Endpoint URL.</summary>
    [JsonPropertyName("endpoint")] public string Endpoint { get; }

    /// <summary>Bucket name.</summary>
    [JsonPropertyName("bucket")] public string Bucket { get; }

    /// <summary>Region, or <c>auto</c> for R2.</summary>
    [JsonPropertyName("region")] public string Region { get; }

    /// <summary>Access key ID.</summary>
    [JsonPropertyName("access_key")] public string AccessKey { get; }

    /// <summary>Secret access key.</summary>
    [JsonPropertyName("secret_key")] public string SecretKey { get; }
}

/// <summary>
/// Azure Blob Storage: <c>provider: "blob"</c>. Set <see cref="AccountKey"/> or <see cref="SasToken"/>;
/// when both are set the API uses the account key.
/// </summary>
public sealed class AzureBlobStorage : InlineStorage
{
    /// <summary>Creates Azure Blob credentials.</summary>
    /// <param name="accountName">Storage account name.</param>
    /// <param name="container">Container name.</param>
    public AzureBlobStorage(string accountName, string container)
    {
        AccountName = accountName;
        Container = container;
    }

    /// <summary>Storage account name.</summary>
    [JsonPropertyName("account_name")] public string AccountName { get; }

    /// <summary>Container name.</summary>
    [JsonPropertyName("container")] public string Container { get; }

    /// <summary>Account key (Base64).</summary>
    [JsonPropertyName("account_key")] public string? AccountKey { get; init; }

    /// <summary>SAS token.</summary>
    [JsonPropertyName("sas_token")] public string? SasToken { get; init; }
}

/// <summary>Google Cloud Storage: <c>provider: "gcs"</c>.</summary>
public sealed class GcsStorage : InlineStorage
{
    /// <summary>Creates GCS credentials.</summary>
    /// <param name="projectId">GCP project ID.</param>
    /// <param name="bucket">Bucket name.</param>
    /// <param name="serviceAccountJson">Full service account JSON, as a string.</param>
    public GcsStorage(string projectId, string bucket, string serviceAccountJson)
    {
        ProjectId = projectId;
        Bucket = bucket;
        ServiceAccountJson = serviceAccountJson;
    }

    /// <summary>GCP project ID.</summary>
    [JsonPropertyName("project_id")] public string ProjectId { get; }

    /// <summary>Bucket name.</summary>
    [JsonPropertyName("bucket")] public string Bucket { get; }

    /// <summary>Full service account JSON, as a string.</summary>
    [JsonPropertyName("service_account_json")] public string ServiceAccountJson { get; }
}

/// <summary>Alibaba Cloud OSS: <c>provider: "oss"</c>.</summary>
public sealed class OssStorage : InlineStorage
{
    /// <summary>Creates OSS credentials.</summary>
    /// <param name="endpoint">Endpoint, for example <c>https://oss-cn-hangzhou.aliyuncs.com</c>.</param>
    /// <param name="bucket">Bucket name.</param>
    /// <param name="accessKeyId">Access key ID.</param>
    /// <param name="accessKeySecret">Access key secret.</param>
    public OssStorage(string endpoint, string bucket, string accessKeyId, string accessKeySecret)
    {
        Endpoint = endpoint;
        Bucket = bucket;
        AccessKeyId = accessKeyId;
        AccessKeySecret = accessKeySecret;
    }

    /// <summary>Endpoint URL.</summary>
    [JsonPropertyName("endpoint")] public string Endpoint { get; }

    /// <summary>Bucket name.</summary>
    [JsonPropertyName("bucket")] public string Bucket { get; }

    /// <summary>Access key ID.</summary>
    [JsonPropertyName("access_key_id")] public string AccessKeyId { get; }

    /// <summary>Access key secret.</summary>
    [JsonPropertyName("access_key_secret")] public string AccessKeySecret { get; }
}
