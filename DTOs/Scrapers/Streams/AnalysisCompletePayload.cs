using System.Text.Json;
using System.Text.Json.Serialization;

namespace SailNexus.DTOs.Scrapers.Streams;

/// <summary>
/// kind=analysis_complete — semantic analysis finished.
/// </summary>
public sealed record AnalysisCompletePayload
{
    [JsonPropertyName("analysis_id")]
    public required string AnalysisId { get; init; }

    [JsonPropertyName("success")]
    public required bool Success { get; init; }

    [JsonPropertyName("result_summary")]
    public IReadOnlyDictionary<string, JsonElement> ResultSummary { get; init; } = new Dictionary<string, JsonElement>();
}
