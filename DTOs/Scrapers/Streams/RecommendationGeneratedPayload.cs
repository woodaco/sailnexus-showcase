using System.Text.Json.Serialization;

namespace SailNexus.DTOs.Scrapers.Streams;

/// <summary>
/// kind=recommendation_generated — a user's recommendation set has changed.
/// </summary>
public sealed record RecommendationGeneratedPayload
{
    [JsonPropertyName("user_id")]
    public required string UserId { get; init; }

    [JsonPropertyName("recommendation_count")]
    public required int RecommendationCount { get; init; }

    [JsonPropertyName("recommendation_types")]
    public IReadOnlyList<string> RecommendationTypes { get; init; } = Array.Empty<string>();
}
