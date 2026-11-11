using System.Text.Json.Serialization;

namespace SailNexus.DTOs.Scrapers.Streams;

/// <summary>
/// Payload for the <c>scraper:heartbeat</c> stream — worker liveness ping.
/// </summary>
public sealed record HeartbeatPayload
{
    [JsonPropertyName("scraper_id")]
    public int? ScraperId { get; init; }

    [JsonPropertyName("status")]
    public string? Status { get; init; }

    [JsonPropertyName("item_count")]
    public int ItemCount { get; init; } = 0;
}
