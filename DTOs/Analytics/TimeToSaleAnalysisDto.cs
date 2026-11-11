namespace SailNexus.DTOs.Analytics;

public class TimeToSaleAnalysisDto
{
    public int EstimatedDays { get; set; }
    public int MinDays { get; set; }
    public int MaxDays { get; set; }
    public decimal Confidence { get; set; }
    public Dictionary<string, decimal> InfluencingFactors { get; set; } = new();
    public string OptimalListingSeason { get; set; } = string.Empty;
}