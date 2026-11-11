using System.Text.Json.Serialization;

namespace SailNexus.DTOs.Scrapers;

/// <summary>
/// Crawler run configuration DTO matching Python CrawlerRunConfig
/// </summary>
public class CrawlerRunConfigDto
{
    [JsonPropertyName("wait_until")]
    public string WaitUntil { get; set; } = "networkidle";

    [JsonPropertyName("page_timeout")]
    public int PageTimeout { get; set; } = 60000;

    [JsonPropertyName("simulate_user")]
    public bool SimulateUser { get; set; } = true;

    [JsonPropertyName("magic")]
    public bool Magic { get; set; } = true;

    [JsonPropertyName("override_navigator")]
    public bool OverrideNavigator { get; set; } = true;

    [JsonPropertyName("screenshot")]
    public bool Screenshot { get; set; } = false;

    [JsonPropertyName("exclude_external_links")]
    public bool ExcludeExternalLinks { get; set; } = true;

    [JsonPropertyName("excluded_tags")]
    public string[] ExcludedTags { get; set; } = Array.Empty<string>();

    /// <summary>
    /// Extraction mode - LLM is the ONLY supported method
    /// </summary>
    [JsonPropertyName("extraction_mode")]
    [JsonConverter(typeof(ResilientExtractionModeConverter))]
    public ExtractionMode ExtractionMode { get; set; } = ExtractionMode.Llm;

    /// <summary>
    /// Domain hint for the site-template seeder (e.g. "yachtworld.com").
    /// Logged at job start; consumed by Python's template-loading layer.
    /// </summary>
    [JsonPropertyName("template_domain")]
    public string? TemplateDomain { get; set; }

    /// <summary>
    /// LLM extraction strategy configuration
    /// </summary>
    [JsonPropertyName("extraction_strategy")]
    public ExtractionStrategyDto? ExtractionStrategy { get; set; }

    /// <summary>
    /// Create a DTO from a CrawlerRunConfig entity
    /// </summary>
    public static CrawlerRunConfigDto FromConfig(CrawlerRunConfig config)
    {
        return new CrawlerRunConfigDto
        {
            WaitUntil = config.WaitUntil,
            PageTimeout = config.PageTimeout,
            SimulateUser = config.SimulateUser,
            Magic = config.Magic,
            OverrideNavigator = config.OverrideNavigator,
            Screenshot = config.Screenshot,
            ExcludeExternalLinks = config.ExcludeExternalLinks,
            ExcludedTags = config.ExcludedTags?.ToArray() ?? Array.Empty<string>(),
            ExtractionMode = config.ExtractionMode,
            TemplateDomain = config.TemplateDomain,
            ExtractionStrategy = config.ExtractionStrategy != null
                ? ExtractionStrategyDto.FromStrategy(config.ExtractionStrategy)
                : null
        };
    }
}