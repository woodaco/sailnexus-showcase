using SailNexus.Models.Notifications;

namespace SailNexus.DTOs.Notifications;

public class NotificationDto
{
    public int Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public NotificationType Type { get; set; }
    public NotificationSeverity Severity { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string? ActionUrl { get; set; }
    public DateTime CreatedAt { get; set; }
    public bool IsRead { get; set; }
    public DateTime? ReadAt { get; set; }
    public Dictionary<string, object> Data { get; set; } = new();
    public string? Category { get; set; }
    public string? Icon { get; set; }
}