using SailNexus.DTOs.Notifications;

namespace SailNexus.DTOs.Analytics;

public class DataQualityAlertDto
{
    public int Id { get; set; }
    public int ScraperConfigurationId { get; set; }
    public string ScraperName { get; set; } = string.Empty;
    public DataQualityAlertType Type { get; set; }
    public AlertSeverity Severity { get; set; }
    public string Message { get; set; } = string.Empty;
    public DateTime TriggeredAt { get; set; }
    public bool IsAcknowledged { get; set; }
    public string? AcknowledgedBy { get; set; }
    public DateTime? AcknowledgedAt { get; set; }
    public Dictionary<string, object> Context { get; set; } = new();
}