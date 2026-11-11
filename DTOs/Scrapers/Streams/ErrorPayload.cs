using System.Text.Json;
using System.Text.Json.Serialization;

namespace SailNexus.DTOs.Scrapers.Streams;

/// <summary>
/// Coarse classification of scraper errors. Mirrors
/// <c>ScraperErrorType</c> in <c>scraper_service/streams/schemas.py</c>.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ScraperErrorType
{
    UNKNOWN,
    HTTP,
    TIMEOUT,
    ANTI_BOT,
    EXTRACTION,
    VALIDATION,
}

/// <summary>
/// Payload for the <c>scraper:errors</c> stream — a structured, classified
/// scraper error envelope. The fine-grained <see cref="ErrorCode"/> drives
/// existing .NET-side handling; <see cref="ErrorType"/> is the coarse
/// classification used by dashboards / alerting.
/// </summary>
public sealed record ErrorPayload
{
    /// <summary>Coarse classification (HTTP, TIMEOUT, ANTI_BOT, …).</summary>
    [JsonPropertyName("error_type")]
    public ScraperErrorType ErrorType { get; init; } = ScraperErrorType.UNKNOWN;

    /// <summary>Fine-grained numeric code (mirrors <c>ScraperErrorCode</c>).</summary>
    [JsonPropertyName("error_code")]
    public int ErrorCode { get; init; }

    [JsonPropertyName("message")]
    public required string Message { get; init; }

    [JsonPropertyName("url")]
    public string? Url { get; init; }

    [JsonPropertyName("run_id")]
    public string? RunId { get; init; }

    [JsonPropertyName("scraper_id")]
    public int? ScraperId { get; init; }

    [JsonPropertyName("worker_id")]
    public string? WorkerId { get; init; }

    /// <summary>
    /// Producer-suggested retry delay in seconds (e.g. honoring HTTP
    /// Retry-After on 429 / 503 or anti-bot cooldowns). Null if absent.
    /// </summary>
    [JsonPropertyName("retry_after")]
    public int? RetryAfter { get; init; }

    /// <summary>
    /// Truncated stack trace (≤ 4 KB). Producer field name is <c>stack</c>.
    /// </summary>
    [JsonPropertyName("stack")]
    public string? Stack { get; init; }

    /// <summary>Alias kept so the existing manager code path keeps reading
    /// the truncated trace through its prior name.</summary>
    [JsonIgnore]
    public string? StackTrace => Stack;

    /// <summary>ISO-8601 UTC timestamp of the error.</summary>
    [JsonPropertyName("ts_utc")]
    public DateTime? TsUtc { get; init; }

    [JsonPropertyName("details")]
    public IReadOnlyDictionary<string, JsonElement> Details { get; init; }
        = new Dictionary<string, JsonElement>();
}
