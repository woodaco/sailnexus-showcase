using System.Text.Json;
using System.Text.Json.Serialization;

namespace SailNexus.DTOs.Scrapers.Streams;

/// <summary>
/// One row inside a ListingsPayload.
/// </summary>
public sealed record ExtractedListing
{
    [JsonPropertyName("url")]
    public required string Url { get; init; }

    [JsonPropertyName("title")]
    public string? Title { get; init; }

    [JsonPropertyName("price")]
    public double? Price { get; init; }

    [JsonPropertyName("currency")]
    public string? Currency { get; init; }

    [JsonPropertyName("year")]
    public int? Year { get; init; }

    [JsonPropertyName("make")]
    public string? Make { get; init; }

    [JsonPropertyName("model")]
    public string? Model { get; init; }

    [JsonPropertyName("length_ft")]
    public double? LengthFt { get; init; }

    [JsonPropertyName("location")]
    public string? Location { get; init; }

    [JsonPropertyName("description")]
    public string? Description { get; init; }

    [JsonPropertyName("image_urls")]
    public IReadOnlyList<string> ImageUrls { get; init; } = Array.Empty<string>();

    [JsonPropertyName("raw_fields")]
    public IReadOnlyDictionary<string, JsonElement> RawFields { get; init; } = new Dictionary<string, JsonElement>();
}
