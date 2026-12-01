using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TornadoApi;

/// <summary>
/// Response of <c>GET /usage</c>. Optional fields are present only when the matching configuration or lookup
/// applies to the key. GB values are decimal (1 GB = 1,000,000,000 bytes).
/// </summary>
public sealed class Usage
{
    /// <summary>Account or client name.</summary>
    [JsonPropertyName("client_name")] public string? ClientName { get; init; }

    /// <summary>Jobs created.</summary>
    [JsonPropertyName("usage_count")] public long UsageCount { get; init; }

    /// <summary>Cumulative transferred volume in GB; not the current size of your bucket.</summary>
    [JsonPropertyName("storage_usage_gb")] public double StorageUsageGb { get; init; }

    /// <summary>Volume reserved by in-progress jobs, in GB.</summary>
    [JsonPropertyName("storage_reserved_gb")] public double? StorageReservedGb { get; init; }

    /// <summary>Used plus reserved volume, in GB; used for quota enforcement.</summary>
    [JsonPropertyName("storage_effective_usage_gb")] public double? StorageEffectiveUsageGb { get; init; }

    /// <summary>Start of the billing period, Unix seconds.</summary>
    [JsonPropertyName("billing_period_start")] public long? BillingPeriodStart { get; init; }

    /// <summary>End of the billing period, Unix seconds.</summary>
    [JsonPropertyName("billing_period_end")] public long? BillingPeriodEnd { get; init; }

    /// <summary>Whole GB recorded by the billing counter for the current period.</summary>
    [JsonPropertyName("current_period_usage_gb")] public double? CurrentPeriodUsageGb { get; init; }

    /// <summary>Message when the billing lookup failed.</summary>
    [JsonPropertyName("billing_error")] public string? BillingError { get; init; }

    /// <summary>Storage limit in GB (keys with a limit only).</summary>
    [JsonPropertyName("storage_limit_gb")] public double? StorageLimitGb { get; init; }

    /// <summary>Storage limit in bytes (keys with a limit only).</summary>
    [JsonPropertyName("storage_limit_bytes")] public long? StorageLimitBytes { get; init; }

    /// <summary>Remaining storage in GB before the limit (keys with a limit only).</summary>
    [JsonPropertyName("storage_remaining_gb")] public double? StorageRemainingGb { get; init; }

    /// <summary>Maximum resolution allowed for the key (for example <c>1080</c>).</summary>
    [JsonPropertyName("max_resolution_limit")] public string? MaxResolutionLimit { get; init; }

    /// <summary>Maximum video duration allowed for the key, in seconds.</summary>
    [JsonPropertyName("max_duration_limit_seconds")] public long? MaxDurationLimitSeconds { get; init; }

    /// <summary>Maximum file size per video, in bytes.</summary>
    [JsonPropertyName("max_filesize_limit_bytes")] public long? MaxFilesizeLimitBytes { get; init; }

    /// <summary>Maximum file size per video in MiB, despite the historical <c>_mb</c> name.</summary>
    [JsonPropertyName("max_filesize_limit_mb")] public double? MaxFilesizeLimitMb { get; init; }

    /// <summary>Explanation sent instead of counters, for marketplace callers.</summary>
    [JsonPropertyName("note")] public string? Note { get; init; }

    /// <summary>Fields this SDK version does not model.</summary>
    [JsonExtensionData] public Dictionary<string, JsonElement>? AdditionalProperties { get; set; }
}
