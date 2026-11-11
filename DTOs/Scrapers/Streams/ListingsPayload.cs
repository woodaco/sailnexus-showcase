using System.Text.Json;
using System.Text.Json.Serialization;

namespace SailNexus.DTOs.Scrapers.Streams;

/// <summary>
/// kind=boat — a batch of scraped boat listings.
/// </summary>
public sealed record ListingsPayload
{
    [JsonPropertyName("listings")]
    public required IReadOnlyList<ExtractedListing> Listings { get; init; }

    [JsonPropertyName("count")]
    public required int Count { get; init; }

    [JsonPropertyName("dom_capture")]
    public IReadOnlyDictionary<string, JsonElement>? DomCapture { get; init; }

    [JsonPropertyName("metadata")]
    public IReadOnlyDictionary<string, JsonElement> Metadata { get; init; } = new Dictionary<string, JsonElement>();
}
