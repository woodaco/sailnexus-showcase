using System.Text.Json;
using System.Text.Json.Serialization;

namespace SailNexus.DTOs.Scrapers.Streams;

/// <summary>
/// kind=market_update — market-level broadcast event.
/// </summary>
public sealed record MarketUpdatePayload
{
    [JsonPropertyName("update_type")]
    public required string UpdateType { get; init; }

    [JsonPropertyName("segments")]
    public IReadOnlyList<string> Segments { get; init; } = Array.Empty<string>();

    [JsonPropertyName("metadata")]
    public IReadOnlyDictionary<string, JsonElement> Metadata { get; init; } = new Dictionary<string, JsonElement>();
}
