namespace SailNexus.DTOs.Semantic;

public class ScraperLearningProfileDto
{
    public int ScraperId { get; set; }
    public string ScraperName { get; set; } = "";
    public int TotalRules { get; set; }
    public int ActiveRules { get; set; }
    public decimal AveragePerformance { get; set; }
    public string LearningMaturity { get; set; } = "";
    public List<string> Strengths { get; set; } = new();
    public List<string> ImprovementAreas { get; set; } = new();
    public List<LearningEventDto> RecentLearnings { get; set; } = new();
    public List<PerformanceDataPointDto> PerformanceTrends { get; set; } = new();
    public DateTime LastOptimization { get; set; }
    public DateTime NextOptimizationRecommended { get; set; }
}

/// <summary>
/// DTO for performance data points in trends
/// </summary>
public class PerformanceDataPointDto
{
    public DateTime Timestamp { get; set; }
    public decimal Value { get; set; }
    public string Metric { get; set; } = "";
    public string? Label { get; set; }
    public Dictionary<string, object> Metadata { get; set; } = new();
}