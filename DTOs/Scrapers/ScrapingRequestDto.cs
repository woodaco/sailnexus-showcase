using System.Text.Json.Serialization;

namespace SailNexus.DTOs.Scrapers;

/// <summary>
/// Fetch strategy for the Python AntiBotFetcher. Mirrors
/// integrations.anti_bot.FetchStrategy on the Python side.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum AntiBotStrategy
{
    /// <summary>Adaptive learner decides (default).</summary>
    Auto,
    /// <summary>Skip direct HTTP attempt, always use FlareSolverr.</summary>
    ForceFlaresolverr,
    /// <summary>Never touch FlareSolverr — direct HTTP only.</summary>
    DirectOnly,
}

/// <summary>
/// Strongly-typed request DTO that matches Python ScrapingRequest model exactly
/// Field names and serialization must match Python service expectations
/// </summary>
public class ScrapingRequestDto
{
    [JsonPropertyName("url")]
    public required string Url { get; set; }

    [JsonPropertyName("config")]
    public required CrawlerRunConfigDto Config { get; set; }

    [JsonPropertyName("run_id")]
    public int RunId { get; set; }

    [JsonPropertyName("scraper_id")]
    public int ScraperId { get; set; }

    [JsonPropertyName("data_type")]
    public string DataType { get; set; } = "generic";

    [JsonPropertyName("browser_config")]
    public BrowserConfigDto? BrowserConfig { get; set; }

    [JsonPropertyName("use_intelligent_discovery")]
    public bool UseIntelligentDiscovery { get; set; } = false;

    [JsonPropertyName("discovery_config")]
    public DiscoveryConfigDto? DiscoveryConfig { get; set; }

    [JsonPropertyName("force_rescrape")]
    public bool ForceRescrape { get; set; } = false;

    /// <summary>
    /// Optional enrichment job ID for callback matching in boat enrichment flows
    /// </summary>
    [JsonPropertyName("enrichment_job_id")]
    public int? EnrichmentJobId { get; set; }

    /// <summary>
    /// Boat make for enrichment context
    /// </summary>
    [JsonPropertyName("make")]
    public string? Make { get; set; }

    /// <summary>
    /// Boat model for enrichment context
    /// </summary>
    [JsonPropertyName("model")]
    public string? Model { get; set; }

    /// <summary>
    /// Anti-bot fetch strategy — honored end-to-end by the Python AntiBotFetcher.
    /// Serialized as a lowercase snake_case string
    /// ("auto" | "force_flaresolverr" | "direct_only") to match the Python
    /// enum values.
    /// </summary>
    [JsonPropertyName("anti_bot_strategy")]
    public string AntiBotStrategy { get; set; } = "auto";

    /// <summary>
    /// Optional content filter CSS selector
    /// </summary>
    [JsonPropertyName("content_filter")]
    public string? ContentFilter { get; set; }
}

