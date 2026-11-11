namespace SailNexus.DTOs.Analytics;

public class DataQualityMetricsDto
{
    public string Source { get; set; } = "";
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public int TotalListings { get; set; }
    public int ListingsWithIssues { get; set; }
    public double AverageQualityScore { get; set; }
    public Dictionary<string, int> IssueTypeCount { get; set; } = new();
    public Dictionary<string, double> QualityScoreBySource { get; set; } = new();
    public List<string> MostCommonIssues { get; set; } = new();
    public double QualityTrend { get; set; }
}