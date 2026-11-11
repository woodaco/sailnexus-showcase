namespace SailNexus.DTOs.Semantic;

/// <summary>
/// DTO for competitive analysis results
/// </summary>
public class CompetitiveAnalysisDto
{
    public string AnalysisId { get; set; } = "";
    public DateTime AnalysisDate { get; set; }
    public string MarketCategory { get; set; } = "";
    public string AnalysisScope { get; set; } = "";
    public decimal OverallCompetitiveScore { get; set; }
    public string MarketPosition { get; set; } = "";

    /// <summary>
    /// Detailed competitor analysis
    /// </summary>
    public List<CompetitorAnalysisDto> Competitors { get; set; } = new();

    /// <summary>
    /// Market share analysis
    /// </summary>
    public MarketShareAnalysisDto MarketShare { get; set; } = new();

    /// <summary>
    /// Competitive strengths and weaknesses
    /// </summary>
    public CompetitivePositionDto CompetitivePosition { get; set; } = new();

    public List<StrategicRecommendationDto> StrategicRecommendations { get; set; } = new();

    /// <summary>
    /// Competitive threats and opportunities
    /// </summary>
    public List<CompetitiveThreatDto> Threats { get; set; } = new();
    public List<CompetitiveOpportunityDto> Opportunities { get; set; } = new();
}