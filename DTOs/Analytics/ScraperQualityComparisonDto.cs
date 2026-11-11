namespace SailNexus.DTOs.Analytics;

public class ScraperQualityComparisonDto
{
    public int ScraperConfigurationId { get; set; }
    public string ScraperName { get; set; } = string.Empty;
    public DataQualityScoreDto QualityScore { get; set; } = new();
    public Dictionary<string, double> MetricAverages { get; set; } = new();
    public int Rank { get; set; }
    public List<string> StrengthAreas { get; set; } = new();
    public List<string> ImprovementAreas { get; set; } = new();
}