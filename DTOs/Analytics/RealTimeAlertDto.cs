namespace SailNexus.DTOs.Analytics;

public class RealTimeAlertDto
{
    public string AlertType { get; set; } = string.Empty;
    public string Severity { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; }
    public Dictionary<string, object> Context { get; set; } = new();
    public List<string> RecommendedActions { get; set; } = new();
}