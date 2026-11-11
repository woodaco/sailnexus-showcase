namespace SailNexus.DTOs.Boats;

public class BlueWaterRatingDto
{
    public decimal? OverallScore { get; set; }
    public decimal? SeaworthinessScore { get; set; }
    public decimal? SelfSufficiencyScore { get; set; }
    public decimal? HandlingScore { get; set; }
    public decimal? SafetyScore { get; set; }
    public decimal? ComfortScore { get; set; }
    public decimal? ReliabilityScore { get; set; }
    public string? AnalysisNotes { get; set; }
    public string? UpgradeRecommendations { get; set; }
    public bool HasWatermaker { get; set; }
    public bool HasSSBRadio { get; set; }
    public bool HasSolarPanels { get; set; }
    public bool HasWindVane { get; set; }
    public bool HasLiferaft { get; set; }
    public bool HasEPIRB { get; set; }
}