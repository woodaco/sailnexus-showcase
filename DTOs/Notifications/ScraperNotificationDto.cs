using SailNexus.DTOs.Scrapers;
using SailNexus.Models.Notifications;

namespace SailNexus.DTOs.Notifications;

public class ScraperNotificationDto
{
    public int ScraperConfigurationId { get; set; }
    public string ScraperName { get; set; } = string.Empty;
    public ScraperEventType EventType { get; set; }
    public NotificationSeverity Severity { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
    public Dictionary<string, object> EventData { get; set; } = new();
    public List<string> Recipients { get; set; } = new();
    public List<NotificationChannel> Channels { get; set; } = new();
}