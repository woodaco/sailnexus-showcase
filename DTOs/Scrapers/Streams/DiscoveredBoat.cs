using System.Text.Json.Serialization;

namespace SailNexus.DTOs.Scrapers.Streams;

/// <summary>
/// A single boat URL discovered during a discovery crawl.
/// </summary>
public sealed record DiscoveredBoat
{
    [JsonPropertyName("url")]
    public required string Url { get; init; }

    [JsonPropertyName("title")]
    public string? Title { get; init; }

    [JsonPropertyName("snippet")]
    public string? Snippet { get; init; }

    [JsonPropertyName("quality_score")]
    public double? QualityScore { get; init; }
}
