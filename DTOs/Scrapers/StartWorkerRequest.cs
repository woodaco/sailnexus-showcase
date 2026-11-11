using System.ComponentModel.DataAnnotations;

namespace SailNexus.DTOs.Scrapers;

/// <summary>
/// Request to start a Crawl4AI scraping session for a scraper
/// </summary>
public class StartWorkerRequest
{
    /// <summary>
    /// List of target URLs to scrape
    /// </summary>
    [Required]
    public List<string> TargetUrls { get; set; } = new();

    /// <summary>
    /// Optional Crawl4AI configuration overrides
    /// </summary>
    public Dictionary<string, object>? Configuration { get; set; }

    /// <summary>
    /// Priority level for the session (1-5, higher = more priority)
    /// </summary>
    [Range(1, 5)]
    public int Priority { get; set; } = 3;

    /// <summary>
    /// Optional session ID (auto-generated if not provided)
    /// </summary>
    public string? SessionId { get; set; }

    /// <summary>
    /// Extraction type for Crawl4AI (llm, css, xpath, etc.)
    /// </summary>
    public string ExtractionType { get; set; } = "llm";

    /// <summary>
    /// Whether to use anti-detection features
    /// </summary>
    public bool UseAntiDetection { get; set; } = true;

    /// <summary>
    /// Whether to simulate user behavior
    /// </summary>
    public bool SimulateUser { get; set; } = true;
}