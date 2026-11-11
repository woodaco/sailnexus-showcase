using System.Text.Json;
using System.Text.Json.Serialization;

namespace SailNexus.DTOs.Scrapers.Streams;

/// <summary>
/// Detailed progress event (phase / subphase / metrics).
/// </summary>
public sealed record ProgressPayload
{
    [JsonPropertyName("phase")]
    public string? Phase { get; init; }

    [JsonPropertyName("subphase")]
    public string? Subphase { get; init; }

    [JsonPropertyName("percent")]
    public double? Percent { get; init; }

    [JsonPropertyName("message")]
    public string? Message { get; init; }

    [JsonPropertyName("items_found")]
    public int ItemsFound { get; init; } = 0;

    [JsonPropertyName("items_processed")]
    public int ItemsProcessed { get; init; } = 0;

    [JsonPropertyName("items_added")]
    public int ItemsAdded { get; init; } = 0;

    [JsonPropertyName("items_updated")]
    public int ItemsUpdated { get; init; } = 0;

    [JsonPropertyName("items_skipped")]
    public int ItemsSkipped { get; init; } = 0;

    [JsonPropertyName("items_errored")]
    public int ItemsErrored { get; init; } = 0;

    [JsonPropertyName("urls_visited")]
    public int UrlsVisited { get; init; } = 0;

    [JsonPropertyName("urls_pending")]
    public int UrlsPending { get; init; } = 0;

    [JsonPropertyName("current_url")]
    public string? CurrentUrl { get; init; }

    [JsonPropertyName("metadata")]
    public IReadOnlyDictionary<string, JsonElement> Metadata { get; init; } = new Dictionary<string, JsonElement>();
}
