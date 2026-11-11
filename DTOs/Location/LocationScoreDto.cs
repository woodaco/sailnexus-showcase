namespace SailNexus.DTOs.Location;

/// <summary>
/// location intelligence score for a boat listing
/// </summary>
public class LocationScoreDto
{
    public int BoatListingId { get; set; }
    public string Location { get; set; } = "";
    public decimal OverallScore { get; set; } // 0-100

    // Component Scores (all 0-100)
    public decimal DemandScore { get; set; }
    public decimal AccessibilityScore { get; set; }
    public decimal MarketConditionsScore { get; set; }
    public decimal TravelCostScore { get; set; }
    public decimal UserPreferenceScore { get; set; }
    public decimal CompetitionScore { get; set; }
    public decimal EconomicScore { get; set; }

    // Detailed Breakdown
    public Dictionary<string, decimal> ScoreBreakdown { get; set; } = new();

    // Narrative Insights
    public string Explanation { get; set; } = "";
    public List<string> Positives { get; set; } = new();
    public List<string> Considerations { get; set; } = new();
    public List<string> Challenges { get; set; } = new();
    public List<string> Recommendations { get; set; } = new();

    // Qualitative summary labels — derived server-side from the component scores
    // + market intelligence so the SPA renders real, consistent labels rather
    // than re-deriving (or fabricating) them per render.
    public string MarketActivity { get; set; } = "";      // High | Moderate | Low (from DemandScore)
    public string CompetitionLevel { get; set; } = "";    // Low | Moderate | High (from CompetitionScore)
    public string AccessibilityLevel { get; set; } = "";  // Excellent | Good | Moderate | Limited (from AccessibilityScore)
    public List<string> PrimaryFactors { get; set; } = new();   // strongest score drivers
    public List<string> DemandFactors { get; set; } = new();    // demand drivers from market intelligence
    public List<string> EconomicFactors { get; set; } = new();  // economic drivers from market intelligence

    /// <summary>
    /// Formatted driving time from the user's home (e.g. "5h 30m"), derived from
    /// <see cref="TravelAnalysis"/>. Empty when the user has no home location set.
    /// </summary>
    public string TravelTime { get; set; } = "";

    // Supporting Data
    public TravelAnalysisDto? TravelAnalysis { get; set; }
    public GeographicMarketIntelligenceDto? MarketIntelligence { get; set; }

    public DateTime CalculatedAt { get; set; } = DateTime.UtcNow;
}
