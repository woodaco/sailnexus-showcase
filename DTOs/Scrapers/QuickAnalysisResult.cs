namespace SailNexus.DTOs.Scrapers;

/// <summary>
/// Result of quick website analysis for template generation
/// </summary>
public class QuickAnalysisResult
{
    /// <summary>
    /// URL that was analyzed
    /// </summary>
    public string Url { get; set; } = "";

    /// <summary>
    /// Domain detected (e.g., yachtworld.com, boats.com)
    /// </summary>
    public string Domain { get; set; } = "";

    /// <summary>
    /// Whether this is a supported sailboat marketplace
    /// </summary>
    public bool IsSupported { get; set; }

    /// <summary>
    /// Confidence score of the analysis (0.0 to 1.0)
    /// </summary>
    public decimal ConfidenceScore { get; set; }

    /// <summary>
    /// Main content structure detected
    /// </summary>
    public string ContentStructure { get; set; } = "";

    /// <summary>
    /// Key selectors identified for boat listings
    /// </summary>
    public Dictionary<string, string> KeySelectors { get; set; } = new();

    /// <summary>
    /// Pagination pattern detected
    /// </summary>
    public string? PaginationPattern { get; set; }

    /// <summary>
    /// Whether listings are paginated
    /// </summary>
    public bool HasPagination { get; set; }

    /// <summary>
    /// Estimated number of listings found on page
    /// </summary>
    public int EstimatedListingCount { get; set; }

    /// <summary>
    /// List of potential boat data fields detected
    /// </summary>
    public List<string> DetectedFields { get; set; } = new();

    /// <summary>
    /// Any warnings or issues found during analysis
    /// </summary>
    public List<string> Warnings { get; set; } = new();

    /// <summary>
    /// Suggested next steps for full template generation
    /// </summary>
    public List<string> NextSteps { get; set; } = new();

    public double ProcessingTimeMs { get; set; }

    /// <summary>
    /// Timestamp of analysis
    /// </summary>
    public DateTime AnalyzedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Estimated complexity level (Simple, Medium, Complex, Advanced)
    /// </summary>
    public string EstimatedComplexity { get; set; } = "Medium";


    /// <summary>
    /// Support level for this website (Full, Partial, Experimental, None)
    /// </summary>
    public string SupportLevel { get; set; } = "Experimental";

    /// <summary>
    /// Estimated time to generate template in minutes
    /// </summary>
    public int EstimatedGenerationTime { get; set; } = 5;

    /// <summary>
    /// Required features for scraping this website
    /// </summary>
    public List<string> RequiredFeatures { get; set; } = new();
}