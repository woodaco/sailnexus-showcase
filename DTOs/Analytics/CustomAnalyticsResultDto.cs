namespace SailNexus.DTOs.Analytics;

public class CustomAnalyticsResultDto
{
    public string QueryDescription { get; set; } = string.Empty;
    public DateTime ExecutedAt { get; set; }
    public Dictionary<string, object> Results { get; set; } = new();
    public int RecordsProcessed { get; set; }
    public decimal ExecutionTime { get; set; }
}