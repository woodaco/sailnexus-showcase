namespace SailNexus.DTOs.Semantic;

public class InsightSummaryDto
{
    public int TotalInsights { get; set; }
    public int ActionableInsights { get; set; }
    public int HighPriorityInsights { get; set; }
    public string KeyTheme { get; set; } = "";
    public List<string> TopRecommendations { get; set; } = new();
    public string Category { get; set; } = "";
    public decimal ConfidenceScore { get; set; }
    public DateTime GeneratedAt { get; set; }
}