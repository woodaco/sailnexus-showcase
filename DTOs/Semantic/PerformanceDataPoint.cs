namespace SailNexus.DTOs.Semantic;

/// <summary>
/// Performance data point over time
/// </summary>
public class PerformanceDataPoint
{
    /// <summary>
    /// Timestamp for this data point
    /// </summary>
    public DateTime Timestamp { get; set; }

    /// <summary>
    /// Performance metric values at this time
    /// </summary>
    public Dictionary<string, decimal> MetricValues { get; set; } = new();

    /// <summary>
    /// Context information for this measurement
    /// </summary>
    public string Context { get; set; } = "";
}