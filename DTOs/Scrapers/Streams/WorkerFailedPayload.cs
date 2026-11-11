using System.Text.Json.Serialization;

namespace SailNexus.DTOs.Scrapers.Streams;

/// <summary>
/// kind=failed — worker-level failure (distinct from run-level errors).
/// </summary>
public sealed record WorkerFailedPayload
{
    [JsonPropertyName("worker_id")]
    public required string WorkerId { get; init; }

    [JsonPropertyName("scraper_id")]
    public int? ScraperId { get; init; }

    [JsonPropertyName("error_message")]
    public required string ErrorMessage { get; init; }

    [JsonPropertyName("error_code")]
    public int? ErrorCode { get; init; }

    [JsonPropertyName("stack_trace")]
    public string? StackTrace { get; init; }
}
