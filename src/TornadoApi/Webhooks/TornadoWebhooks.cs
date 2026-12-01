using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using TornadoApi.Internal;

namespace TornadoApi.Webhooks;

/// <summary>
/// Helpers to check and read the notifications Tornado API sends to your server.
/// </summary>
/// <remarks>
/// <para>
/// Organization endpoints created with <b>Simple key</b> verification send the saved key in
/// <see cref="KeyHeaderName"/>: check it with <see cref="VerifyKey"/>.
/// </para>
/// <para>
/// Per-job notifications can carry <see cref="SignatureHeaderName"/> in the form <c>t=&lt;unix-seconds&gt;,v1=&lt;hex-hmac&gt;</c>.
/// <see cref="TryParseSignatureHeader"/> reads it and <see cref="WebhookSignatureHeader.IsTimestampWithin(TimeSpan)"/> enforces
/// your replay window. The public documentation does not state the HMAC algorithm, the signed message or where the
/// secret comes from, so this SDK does not compute the HMAC itself.
/// </para>
/// </remarks>
public static class TornadoWebhooks
{
    /// <summary>Header carrying the simple key of an organization endpoint.</summary>
    public const string KeyHeaderName = "X-Tornado-Webhook-Key";

    /// <summary>Header carrying the signature of a per-job notification, when signing is enabled.</summary>
    public const string SignatureHeaderName = "X-Tornado-Signature";

    /// <summary>
    /// Compares the <see cref="KeyHeaderName"/> value received with the key saved when the endpoint was created,
    /// in constant time. Returns <see langword="false"/> when the header is missing or the expected key is empty:
    /// reject the request in both cases.
    /// </summary>
    /// <param name="receivedKey">Value of the <c>X-Tornado-Webhook-Key</c> header, or <see langword="null"/> if absent.</param>
    /// <param name="expectedKey">The key shown once when the endpoint was created.</param>
    public static bool VerifyKey(string? receivedKey, string? expectedKey)
    {
        if (string.IsNullOrEmpty(expectedKey) || receivedKey is null)
        {
            return false;
        }

        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(receivedKey),
            Encoding.UTF8.GetBytes(expectedKey));
    }

    /// <summary>
    /// Parses a <c>t=&lt;unix-seconds&gt;,v1=&lt;hex-hmac&gt;</c> signature header. Returns <see langword="false"/> when
    /// the header is missing or malformed; never treat a missing signature as verified.
    /// </summary>
    /// <param name="headerValue">Value of the <c>X-Tornado-Signature</c> header.</param>
    /// <param name="signature">The parsed header when the method returns <see langword="true"/>.</param>
    public static bool TryParseSignatureHeader(string? headerValue, [NotNullWhen(true)] out WebhookSignatureHeader? signature)
    {
        signature = null;
        if (string.IsNullOrWhiteSpace(headerValue))
        {
            return false;
        }

        long? timestamp = null;
        var signatures = new List<string>();
        foreach (var rawPart in headerValue.Split(','))
        {
            var part = rawPart.Trim();
            var separator = part.IndexOf('=');
            if (separator <= 0)
            {
                return false;
            }

            var name = part[..separator].Trim();
            var value = part[(separator + 1)..].Trim();
            if (name == "t")
            {
                if (timestamp is not null
                    || !long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds)
                    || seconds > WebhookSignatureHeader.MaxUnixSeconds)
                {
                    return false;
                }

                timestamp = seconds;
            }
            else if (name == "v1")
            {
                if (value.Length == 0 || !IsHex(value))
                {
                    return false;
                }

                signatures.Add(value);
            }
        }

        if (timestamp is null || signatures.Count == 0)
        {
            return false;
        }

        signature = new WebhookSignatureHeader(timestamp.Value, signatures);
        return true;
    }

    /// <summary>Reads a per-job notification (<c>job_completed</c>, <c>job_failed</c>, <c>batch_completed</c>…).</summary>
    /// <param name="json">The raw request body.</param>
    /// <exception cref="JsonException">The body is not a JSON object.</exception>
    public static JobWebhookEvent ParseJobEvent(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        return JsonSerializer.Deserialize(json, TornadoJsonContext.Default.JobWebhookEvent)
            ?? throw new JsonException("The webhook body is not a JSON object.");
    }

    /// <summary>Reads a per-job notification from the raw UTF-8 body.</summary>
    /// <param name="utf8Json">The raw request body.</param>
    /// <exception cref="JsonException">The body is not a JSON object.</exception>
    public static JobWebhookEvent ParseJobEvent(ReadOnlySpan<byte> utf8Json) =>
        JsonSerializer.Deserialize(utf8Json, TornadoJsonContext.Default.JobWebhookEvent)
        ?? throw new JsonException("The webhook body is not a JSON object.");

    /// <summary>Reads an organization endpoint notification (<c>job.completed</c>, <c>job.failed</c>).</summary>
    /// <param name="json">The raw request body.</param>
    /// <exception cref="JsonException">The body is not a JSON object.</exception>
    public static OrganizationWebhookEvent ParseOrganizationEvent(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        return JsonSerializer.Deserialize(json, TornadoJsonContext.Default.OrganizationWebhookEvent)
            ?? throw new JsonException("The webhook body is not a JSON object.");
    }

    /// <summary>Reads an organization endpoint notification from the raw UTF-8 body.</summary>
    /// <param name="utf8Json">The raw request body.</param>
    /// <exception cref="JsonException">The body is not a JSON object.</exception>
    public static OrganizationWebhookEvent ParseOrganizationEvent(ReadOnlySpan<byte> utf8Json) =>
        JsonSerializer.Deserialize(utf8Json, TornadoJsonContext.Default.OrganizationWebhookEvent)
        ?? throw new JsonException("The webhook body is not a JSON object.");

    private static bool IsHex(string value)
    {
        foreach (var c in value)
        {
            if (!char.IsAsciiHexDigit(c))
            {
                return false;
            }
        }

        return true;
    }
}

/// <summary>A parsed <c>X-Tornado-Signature</c> header.</summary>
public sealed class WebhookSignatureHeader
{
    internal const long MaxUnixSeconds = 253402300799; // 9999-12-31T23:59:59Z

    internal WebhookSignatureHeader(long timestamp, IReadOnlyList<string> v1Signatures)
    {
        Timestamp = timestamp;
        V1Signatures = v1Signatures;
    }

    /// <summary>The <c>t</c> value: signing time in Unix seconds.</summary>
    public long Timestamp { get; }

    /// <summary><see cref="Timestamp"/> as a UTC date.</summary>
    public DateTimeOffset TimestampUtc => DateTimeOffset.FromUnixTimeSeconds(Timestamp);

    /// <summary>Every <c>v1</c> value, as hexadecimal text.</summary>
    public IReadOnlyList<string> V1Signatures { get; }

    /// <summary>
    /// <see langword="true"/> when the signing time is within <paramref name="tolerance"/> of the current time.
    /// Reject the notification otherwise: retries are signed again, so a replayed old signature is suspicious.
    /// </summary>
    /// <param name="tolerance">Your replay window.</param>
    public bool IsTimestampWithin(TimeSpan tolerance) => IsTimestampWithin(tolerance, DateTimeOffset.UtcNow);

    /// <summary>Same as <see cref="IsTimestampWithin(TimeSpan)"/>, against a given current time.</summary>
    /// <param name="tolerance">Your replay window.</param>
    /// <param name="now">The current time.</param>
    public bool IsTimestampWithin(TimeSpan tolerance, DateTimeOffset now)
    {
        if (tolerance < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(tolerance), "The tolerance cannot be negative.");
        }

        return (now - TimestampUtc).Duration() <= tolerance;
    }
}
