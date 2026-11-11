using System.Text.Json;
using System.Text.Json.Serialization;

namespace SailNexus.DTOs.Scrapers.Streams;

/// <summary>
/// kind=quality_prediction — quality-predictor output.
/// </summary>
public sealed record QualityPredictionPayload
{
    [JsonPropertyName("url")]
    public required string Url { get; init; }

    [JsonPropertyName("quality_score")]
    public required double QualityScore { get; init; }

    [JsonPropertyName("confidence")]
    public required double Confidence { get; init; }

    [JsonPropertyName("features")]
    public IReadOnlyDictionary<string, JsonElement> Features { get; init; } = new Dictionary<string, JsonElement>();
}
