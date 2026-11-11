using System.Text.Json;
using System.Text.Json.Serialization;

namespace SailNexus.DTOs.Scrapers.Streams;

/// <summary>
/// kind=recommendations — bulk recommendations.
/// </summary>
public sealed record RecommendationsPayload
{
    [JsonPropertyName("scraper_id")]
    public required int ScraperId { get; init; }

    [JsonPropertyName("analysis_id")]
    public required string AnalysisId { get; init; }

    [JsonPropertyName("recommendations")]
    public IReadOnlyList<IReadOnlyDictionary<string, JsonElement>> Recommendations { get; init; } = Array.Empty<IReadOnlyDictionary<string, JsonElement>>();

    [JsonPropertyName("metadata")]
    public IReadOnlyDictionary<string, JsonElement> Metadata { get; init; } = new Dictionary<string, JsonElement>();
}
