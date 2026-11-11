using System.Text.Json;
using System.Text.Json.Serialization;

namespace SailNexus.DTOs.Scrapers.Streams;

/// <summary>
/// kind=seed_item — one seeded fixture item.
/// </summary>
public sealed record FixtureSeedItemPayload
{
    [JsonPropertyName("seed_id")]
    public required string SeedId { get; init; }

    [JsonPropertyName("item_data")]
    public IReadOnlyDictionary<string, JsonElement> ItemData { get; init; } = new Dictionary<string, JsonElement>();
}
