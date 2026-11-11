using System.Text.Json;
using System.Text.Json.Serialization;

namespace SailNexus.DTOs.Scrapers.Streams;

/// <summary>
/// Payload for the <c>scraper:status</c> stream — run-level status transitions.
/// </summary>
public sealed record StatusPayload
{
    [JsonPropertyName("status")]
    public required string Status { get; init; }

    [JsonPropertyName("scraper_configuration_id")]
    public required int ScraperConfigurationId { get; init; }

    [JsonPropertyName("session_id")]
    public string? SessionId { get; init; }

    [JsonPropertyName("items_scraped")]
    public int ItemsScraped { get; init; } = 0;

    [JsonPropertyName("error_message")]
    public string? ErrorMessage { get; init; }

    [JsonPropertyName("stack_trace")]
    public string? StackTrace { get; init; }

    [JsonPropertyName("error_code")]
    public int? ErrorCode { get; init; }

    [JsonPropertyName("details")]
    public IReadOnlyDictionary<string, JsonElement> Details { get; init; } = new Dictionary<string, JsonElement>();

    [JsonPropertyName("results")]
    public CrawlResultSummary? Results { get; init; }
}
