namespace SailNexus.DTOs.Analytics;

public class MarketInsightReportDto
{
    public string ReportType { get; set; } = string.Empty;
    public DateTime GeneratedAt { get; set; }
    public Dictionary<string, object> KeyFindings { get; set; } = new();
    public List<string> Recommendations { get; set; } = new();
    public List<ChartDataDto> Charts { get; set; } = new();
}