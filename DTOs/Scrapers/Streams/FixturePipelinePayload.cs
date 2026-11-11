using System.Text.Json;
using System.Text.Json.Serialization;

namespace SailNexus.DTOs.Scrapers.Streams;

/// <summary>
/// kind=pipeline_completed — full fixture pipeline finished.
/// </summary>
public sealed record FixturePipelinePayload
{
    [JsonPropertyName("pipeline_id")]
    public required string PipelineId { get; init; }

    [JsonPropertyName("scraper_id")]
    public int? ScraperId { get; init; }

    [JsonPropertyName("status")]
    public required string Status { get; init; }

    [JsonPropertyName("results")]
    public IReadOnlyDictionary<string, JsonElement> Results { get; init; } = new Dictionary<string, JsonElement>();

    [JsonPropertyName("metadata")]
    public IReadOnlyDictionary<string, JsonElement> Metadata { get; init; } = new Dictionary<string, JsonElement>();
}
