using System.Text.Json.Serialization;

namespace SailNexus.DTOs.Scrapers;

/// <summary>
/// Discovery configuration DTO for intelligent crawling matching Python DiscoveryConfig
/// MUST match all properties in scraper_service/models/DiscoveryConfig.py
/// </summary>
public class DiscoveryConfigDto
{
    [JsonPropertyName("url_patterns")]
    public string[] UrlPatterns { get; set; } = new[] { "*" };

    [JsonPropertyName("exclude_patterns")]
    public string[] ExcludePatterns { get; set; } = Array.Empty<string>();

    [JsonPropertyName("keywords")]
    public string[] Keywords { get; set; } = Array.Empty<string>();

    [JsonPropertyName("content_query")]
    public string ContentQuery { get; set; } = "";

    [JsonPropertyName("max_depth")]
    public int MaxDepth { get; set; } = 2;

    [JsonPropertyName("max_pages")]
    public int MaxPages { get; set; } = 50;

    [JsonPropertyName("max_listings_to_process")]
    public int MaxListingsToProcess { get; set; } = 10;

    [JsonPropertyName("score_threshold")]
    public double ScoreThreshold { get; set; } = 0.3;

    [JsonPropertyName("relevance_threshold")]
    public double RelevanceThreshold { get; set; } = 0.4;

    [JsonPropertyName("fallback_patterns")]
    public string[] FallbackPatterns { get; set; } = Array.Empty<string>();

    [JsonPropertyName("strategy")]
    public string Strategy { get; set; } = "best_first";

    [JsonPropertyName("include_external")]
    public bool IncludeExternal { get; set; } = false;

    [JsonPropertyName("scorer_weight")]
    public double ScorerWeight { get; set; } = 0.8;

    [JsonPropertyName("page_timeout")]
    public int PageTimeout { get; set; } = 30000;

    [JsonPropertyName("simulate_user")]
    public bool SimulateUser { get; set; } = true;

    [JsonPropertyName("magic")]
    public bool Magic { get; set; } = true;

    [JsonPropertyName("word_count_threshold")]
    public int WordCountThreshold { get; set; } = 50;

    [JsonPropertyName("bypass_cache")]
    public bool BypassCache { get; set; } = true;

    [JsonPropertyName("use_sitemap_fallback")]
    public bool UseSitemapFallback { get; set; } = true;

    [JsonPropertyName("use_adaptive_fallback")]
    public bool UseAdaptiveFallback { get; set; } = false;

    [JsonPropertyName("min_results_threshold")]
    public int MinResultsThreshold { get; set; } = 3;

    [JsonPropertyName("adaptive_query")]
    public string AdaptiveQuery { get; set; } = "";

    [JsonPropertyName("adaptive_confidence")]
    public double AdaptiveConfidence { get; set; } = 0.6;

    [JsonPropertyName("adaptive_strategy")]
    public string AdaptiveStrategy { get; set; } = "statistical";

    [JsonPropertyName("adaptive_max_pages")]
    public int AdaptiveMaxPages { get; set; } = 20;

    [JsonPropertyName("adaptive_top_k")]
    public int AdaptiveTopK { get; set; } = 10;

    [JsonPropertyName("verbose")]
    public bool Verbose { get; set; } = true;
}