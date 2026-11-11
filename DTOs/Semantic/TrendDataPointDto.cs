namespace SailNexus.DTOs.Semantic;

/// <summary>
/// DTO for trend data points
/// </summary>
public class TrendDataPointDto
{
    public DateTime Timestamp { get; set; }
    public decimal Value { get; set; }
    public string Metric { get; set; } = "";
    public string Source { get; set; } = "";
}