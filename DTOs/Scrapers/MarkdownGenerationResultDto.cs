namespace SailNexus.DTOs.Scrapers;

/// <summary>
/// Markdown generation result with citations and fit content
/// </summary>
public class MarkdownGenerationResultDto
{
    public string RawMarkdown { get; set; } = "";
    public string? MarkdownWithCitations { get; set; }
    public string? ReferencesMarkdown { get; set; }
    public string? FitMarkdown { get; set; } // Filtered markdown from content filters
    public string? FitHtml { get; set; } // HTML that led to fit_markdown
    public int? WordCount { get; set; }
    public int? ReadingTime { get; set; } // Estimated reading time in minutes
}
