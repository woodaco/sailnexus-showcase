namespace SailNexus.DTOs.Scrapers;

public class ScraperAlertDto
{
    public int Id { get; set; }
    public int ScraperConfigurationId { get; set; }
    public string ScraperName { get; set; } = "";
    public string Name { get; set; } = "";
    public string AlertType { get; set; } = "";
    public string? Condition { get; set; }
    public int ThresholdValue { get; set; }
    public bool IsActive { get; set; }
    public string NotificationEmails { get; set; } = "";
    public DateTime? LastDismissedAt { get; set; }
    public DateTime? SnoozedUntil { get; set; }
    public DateTime CreatedAt { get; set; }
    public string CreatedBy { get; set; } = "";
}