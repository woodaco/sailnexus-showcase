using SailNexus.Models.Scrapers;

namespace SailNexus.Models.Alerts;

/// <summary>
/// Alert history tracking when alerts are triggered
/// </summary>
public class AlertHistory
{
    public int Id { get; set; }

    public int AlertId { get; set; }

    public ScraperAlert Alert { get; set; } = null!;

    public DateTime TriggeredAt { get; set; }

    public string Message { get; set; } = "";

    public double CurrentValue { get; set; }

    public int ThresholdValue { get; set; }

    public string Severity { get; set; } = "";

    public bool NotificationSent { get; set; } = false;

    public string? NotificationError { get; set; }
}
