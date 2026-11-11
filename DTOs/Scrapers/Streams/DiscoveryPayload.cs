using System.Text.Json;
using System.Text.Json.Serialization;

namespace SailNexus.DTOs.Scrapers.Streams;

/// <summary>
/// kind=discovery — URLs found during discovery crawl.
/// </summary>
public sealed record DiscoveryPayload
{
    [JsonPropertyName("scraper_id")]
    public required int ScraperId { get; init; }

    [JsonPropertyName("discovered_boats")]
    public IReadOnlyList<DiscoveredBoat> DiscoveredBoats { get; init; } = Array.Empty<DiscoveredBoat>();

    [JsonPropertyName("source_url")]
    public string? SourceUrl { get; init; }

    [JsonPropertyName("metadata")]
    public IReadOnlyDictionary<string, JsonElement> Metadata { get; init; } = new Dictionary<string, JsonElement>();
}
