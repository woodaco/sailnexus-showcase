using System.Text.Json.Serialization;

namespace SailNexus.Services.Scrapers;

/// <summary>
/// Result of a per-scraper reachability check performed by the Python scraper
/// service. Mirrors the ScraperHealthResponse schema in
/// scraper_service/api/scraper_health_api.py — keep the two in sync.
/// </summary>
public class ScraperHealthCheckResult
{
    [JsonPropertyName("scraper_id")]
    public int ScraperId { get; set; }

    [JsonPropertyName("healthy")]
    public bool Healthy { get; set; }

    [JsonPropertyName("status_code")]
    public int? StatusCode { get; set; }

    [JsonPropertyName("response_time_ms")]
    public double ResponseTimeMs { get; set; }

    /// <summary>
    /// Which access path the adaptive strategy took: "direct", "flaresolverr",
    /// "proxy", or "unknown".
    /// </summary>
    [JsonPropertyName("access_method")]
    public string AccessMethod { get; set; } = "unknown";

    [JsonPropertyName("error")]
    public string? Error { get; set; }
}
