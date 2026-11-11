namespace SailNexus.Models.Notifications;

public class NotificationTemplate
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string TemplateType { get; set; } = string.Empty; // NotificationType as string
    public string EventType { get; set; } = string.Empty; // ScraperEventType as string
    public string Subject { get; set; } = string.Empty;
    public string HtmlBody { get; set; } = string.Empty;
    public string PlainTextBody { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string? VariableNames { get; set; } // Comma-separated list
    public bool IsActive { get; set; } = true;
    public string CreatedBy { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Reads/writes the same value as UpdatedAt.
    /// </summary>
    public DateTime LastModified
    {
        get => UpdatedAt;
        set => UpdatedAt = value;
    }
}
