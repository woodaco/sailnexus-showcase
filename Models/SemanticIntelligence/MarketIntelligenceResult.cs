using SailNexus.Models.Scrapers;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.SemanticIntelligence;

/// <summary>
/// Stores market intelligence analysis results from the semantic intelligence system
/// </summary>
public class MarketIntelligenceResult
{
    [Key]
    public int Id { get; set; }

    /// <summary>
    /// Reference to the scraper run that generated this analysis
    /// </summary>
    public int ScraperRunId { get; set; }
    [ForeignKey(nameof(ScraperRunId))]
    public virtual ScraperRun? ScraperRun { get; set; }

    /// <summary>
    /// ID of the scraper configuration that was used
    /// </summary>
    public int ScraperId { get; set; }
    [ForeignKey(nameof(ScraperId))]
    public virtual ScraperConfiguration? ScraperConfiguration { get; set; }

    /// <summary>
    /// Analysis ID from the Python service
    /// </summary>
    [MaxLength(100)]
    public string AnalysisId { get; set; } = "";

    /// <summary>
    /// Scope of the market analysis (, targeted, etc.)
    /// </summary>
    [MaxLength(50)]
    public string AnalysisScope { get; set; } = "";

    /// <summary>
    /// Market overview summary
    /// </summary>
    [Column(TypeName = "text")]
    public string? MarketOverview { get; set; }

    /// <summary>
    /// Overall confidence score of the analysis (0.0 - 1.0)
    /// </summary>
    [Column(TypeName = "decimal(5,4)")]
    public decimal ConfidenceScore { get; set; }

    public long ProcessingTimeMs { get; set; }

    /// <summary>
    /// Number of data points analyzed
    /// </summary>
    public int DataPointsAnalyzed { get; set; }

    /// <summary>
    /// Whether the analysis was successful
    /// </summary>
    public bool Success { get; set; } = true;

    /// <summary>
    /// Error message if analysis failed
    /// </summary>
    [MaxLength(1000)]
    public string? ErrorMessage { get; set; }

    /// <summary>
    /// When the analysis was created
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public virtual ICollection<MarketSegmentResult> MarketSegments { get; set; } = new List<MarketSegmentResult>();
}
