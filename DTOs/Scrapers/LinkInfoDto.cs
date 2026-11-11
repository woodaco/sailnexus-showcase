namespace SailNexus.DTOs.Scrapers;

/// <summary>
/// Link information with Crawl4AI context and scoring
/// </summary>
public class LinkInfoDto
{
    public string Href { get; set; } = ""; // Link target URL - matches Crawl4AI 'href' field exactly
    public string Text { get; set; } = ""; // Link text
    public string? Title { get; set; } // Title attribute
    public string? Context { get; set; } // Surrounding text snippet
    public string? Domain { get; set; } // Domain for external links
    public float? Score { get; set; } // Crawl4AI relevance score
    public bool Internal { get; set; } = true; // Internal vs external link
}