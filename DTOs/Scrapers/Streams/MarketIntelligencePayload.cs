using System.Text.Json;
using System.Text.Json.Serialization;

namespace SailNexus.DTOs.Scrapers.Streams;

/// <summary>
/// kind=market_intelligence — market-level analytics.
/// </summary>
public sealed record MarketIntelligencePayload
{
    [JsonPropertyName("scraper_id")]
    public required int ScraperId { get; init; }

    [JsonPropertyName("analysis_id")]
    public required string AnalysisId { get; init; }

    [JsonPropertyName("segments")]
    public IReadOnlyList<IReadOnlyDictionary<string, JsonElement>> Segments { get; init; } = Array.Empty<IReadOnlyDictionary<string, JsonElement>>();

    [JsonPropertyName("trends")]
    public IReadOnlyDictionary<string, JsonElement> Trends { get; init; } = new Dictionary<string, JsonElement>();

    [JsonPropertyName("price_distribution")]
    public IReadOnlyDictionary<string, JsonElement> PriceDistribution { get; init; } = new Dictionary<string, JsonElement>();
}
