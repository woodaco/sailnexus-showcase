using SailNexus.DTOs.Scrapers;

namespace SailNexus.DTOs.Notifications;

public class NotificationTemplateDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public NotificationType Type { get; set; }
    public ScraperEventType EventType { get; set; }
    public string Subject { get; set; } = string.Empty;
    public string Template { get; set; } = string.Empty;
    public List<string> Variables { get; set; } = new();
    public bool IsActive { get; set; } = true;
    public string CreatedBy { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}