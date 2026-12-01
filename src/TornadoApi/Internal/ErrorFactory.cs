using System;
using System.Net.Http;
using System.Text;
using System.Text.Json;

namespace TornadoApi.Internal;

/// <summary>Turns a non-2xx response into a typed <see cref="TornadoApiException"/>.</summary>
internal static class ErrorFactory
{
    internal const string RedactedText = "[REDACTED]";
    private const int MaxStoredBodyLength = 4096;
    private const int MaxBodyInMessage = 300;
    private const double MaxRetryAfterSeconds = 365 * 24 * 3600;

    public static TornadoApiException Create(
        HttpResponseMessage response, string body, string apiKey, DateTimeOffset now, string method, string path)
    {
        var status = (int)response.StatusCode;
        var text = Redact(body, apiKey);
        var retryAfter = ReadRetryAfterHeader(response, now);

        string? errorCode = null;
        string? errorMessage = null;
        JsonElement? details = null;

        // Some rejections have an empty or plain-text body: parse JSON only when the body looks like an object.
        if (text.AsSpan().TrimStart().StartsWith("{", StringComparison.Ordinal))
        {
            try
            {
                using var document = JsonDocument.Parse(text);
                var root = document.RootElement;
                if (root.ValueKind == JsonValueKind.Object)
                {
                    details = root.Clone();
                    errorCode = ReadText(root, "error");
                    errorMessage = ReadText(root, "message");
                    if (retryAfter is null
                        && root.TryGetProperty("retry_after", out var advice)
                        && advice.ValueKind == JsonValueKind.Number
                        && advice.TryGetDouble(out var seconds)
                        && seconds is >= 0 and <= MaxRetryAfterSeconds)
                    {
                        retryAfter = TimeSpan.FromSeconds(seconds);
                    }
                }
            }
            catch (JsonException)
            {
                // Not JSON after all: keep the raw text only.
            }
        }

        var storedBody = text.Length == 0 ? null : Truncate(text, MaxStoredBodyLength);
        var message = BuildMessage(status, method, path, errorCode, errorMessage, details is null ? storedBody : null);

        return status switch
        {
            400 => new TornadoBadRequestException(message, status, errorCode, errorMessage, storedBody, details, retryAfter),
            401 => new TornadoAuthenticationException(message, status, errorCode, errorMessage, storedBody, details, retryAfter),
            403 => new TornadoPermissionDeniedException(message, status, errorCode, errorMessage, storedBody, details, retryAfter),
            404 => new TornadoNotFoundException(message, status, errorCode, errorMessage, storedBody, details, retryAfter),
            429 => new TornadoRateLimitException(message, status, errorCode, errorMessage, storedBody, details, retryAfter),
            >= 500 => new TornadoServerException(message, status, errorCode, errorMessage, storedBody, details, retryAfter),
            _ => new TornadoApiException(message, status, errorCode, errorMessage, storedBody, details, retryAfter),
        };
    }

    /// <summary>Removes the API key from any text that could reach an exception, in case a server echoed it.</summary>
    public static string Redact(string text, string apiKey) =>
        apiKey.Length >= 8 && text.Contains(apiKey, StringComparison.Ordinal)
            ? text.Replace(apiKey, RedactedText, StringComparison.Ordinal)
            : text;

    private static TimeSpan? ReadRetryAfterHeader(HttpResponseMessage response, DateTimeOffset now)
    {
        var header = response.Headers.RetryAfter;
        if (header?.Delta is { } delta)
        {
            return delta < TimeSpan.Zero ? TimeSpan.Zero : delta;
        }

        if (header?.Date is { } date)
        {
            var wait = date - now;
            return wait < TimeSpan.Zero ? TimeSpan.Zero : wait;
        }

        return null;
    }

    private static string? ReadText(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out var value))
        {
            return null;
        }

        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Null or JsonValueKind.Undefined => null,
            _ => value.GetRawText(),
        };
    }

    private static string BuildMessage(
        int status, string method, string path, string? errorCode, string? errorMessage, string? plainBody)
    {
        var builder = new StringBuilder()
            .Append("Tornado API returned HTTP ").Append(status)
            .Append(" for ").Append(method).Append(" /").Append(path);

        if (errorCode is not null)
        {
            builder.Append(": ").Append(errorCode);
            if (errorMessage is not null && errorMessage != errorCode)
            {
                builder.Append(" - ").Append(errorMessage);
            }
        }
        else if (errorMessage is not null)
        {
            builder.Append(": ").Append(errorMessage);
        }
        else if (!string.IsNullOrWhiteSpace(plainBody) && plainBody.Trim() != "null")
        {
            builder.Append(": ").Append(Truncate(plainBody.Trim(), MaxBodyInMessage));
        }

        return builder.ToString();
    }

    private static string Truncate(string text, int maxLength) =>
        text.Length <= maxLength ? text : string.Concat(text.AsSpan(0, maxLength), "…");
}
