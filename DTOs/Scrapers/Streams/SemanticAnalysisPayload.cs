using System.Text.Json;
using System.Text.Json.Serialization;

namespace SailNexus.DTOs.Scrapers.Streams;

/// <summary>
/// kind=semantic_analysis — clustering + insights output.
/// </summary>
public sealed record SemanticAnalysisPayload
{
    [JsonPropertyName("scraper_id")]
    public required int ScraperId { get; init; }

    [JsonPropertyName("analysis_id")]
    public required string AnalysisId { get; init; }

    [JsonPropertyName("clusters")]
    public IReadOnlyList<IReadOnlyDictionary<string, JsonElement>> Clusters { get; init; } = Array.Empty<IReadOnlyDictionary<string, JsonElement>>();

    [JsonPropertyName("insights")]
    public IReadOnlyDictionary<string, JsonElement> Insights { get; init; } = new Dictionary<string, JsonElement>();

    [JsonPropertyName("metrics")]
    public IReadOnlyDictionary<string, JsonElement> Metrics { get; init; } = new Dictionary<string, JsonElement>();
}
