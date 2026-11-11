namespace SailNexus.DTOs.Semantic;

/// <summary>
/// Scraper-specific adaptation
/// </summary>
public class ScraperAdaptation
{
    public int ScraperConfigId { get; set; }

    /// <summary>
    /// Scraper name/identifier
    /// </summary>
    public string ScraperName { get; set; } = "";

    public string AdaptationType { get; set; } = "";

    /// <summary>
    /// Adaptation description
    /// </summary>
    public string Description { get; set; } = "";

    /// <summary>
    /// Previous performance score
    /// </summary>
    public decimal PreviousScore { get; set; }

    /// <summary>
    /// New performance score after adaptation
    /// </summary>
    public decimal NewScore { get; set; }

    /// <summary>
    /// Performance improvement percentage
    /// </summary>
    public decimal ImprovementPercentage { get; set; }

    /// <summary>
    /// Specific rules updated or created
    /// </summary>
    public List<AdaptationRule> RulesUpdated { get; set; } = new();

    /// <summary>
    /// Confidence in this adaptation
    /// </summary>
    public decimal Confidence { get; set; }

    /// <summary>
    /// Whether this adaptation should be retained
    /// </summary>
    public bool ShouldRetain { get; set; }

    /// <summary>
    /// Impact assessment of the adaptation
    /// </summary>
    public AdaptationImpact Impact { get; set; } = new();
}