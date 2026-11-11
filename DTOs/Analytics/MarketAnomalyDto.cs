namespace SailNexus.DTOs.Analytics;

public class MarketAnomalyDto
{
    public DateTime DetectedAt { get; set; }
    public string AnomalyType { get; set; } = string.Empty;
    public decimal Severity { get; set; }
    public string Description { get; set; } = string.Empty;
    public List<int> AffectedListings { get; set; } = new();
    public string ProbableCause { get; set; } = string.Empty;
}