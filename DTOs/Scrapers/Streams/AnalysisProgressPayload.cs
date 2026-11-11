using System.Text.Json.Serialization;

namespace SailNexus.DTOs.Scrapers.Streams;

/// <summary>
/// kind=analysis_progress — semantic analysis progress ping.
/// </summary>
public sealed record AnalysisProgressPayload
{
    [JsonPropertyName("analysis_id")]
    public required string AnalysisId { get; init; }

    [JsonPropertyName("stage")]
    public required string Stage { get; init; }

    [JsonPropertyName("percent")]
    public required double Percent { get; init; }

    [JsonPropertyName("message")]
    public string? Message { get; init; }
}
